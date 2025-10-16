using System.Collections.Generic;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UnitInfoPanel : MonoBehaviour
{
    public static UnitInfoPanel Instance;
    private PieceComponent currentTarget;
    private int highlightedSkillIndex = -1;

    [Header("UI Elements")]
    public GameObject panel;
    public TextMeshProUGUI nameText;
    public TextMeshProUGUI hpText;
    public TextMeshProUGUI physResText;
    public TextMeshProUGUI magResText;
    public TextMeshProUGUI attackText;
    public TextMeshProUGUI manaText;
    public TextMeshProUGUI staminaText;
    
    [Header("Skill Panel Group")]
    public GameObject skillPanelGroup; // <- Обёртка вокруг всех кнопок скиллов
    public List<Button> skillButtons;

    [Header("Ultimate")]
    public Button ultimateButton;
    public TextMeshProUGUI ultimateLabel;
    public RectTransform ultimateButtonRect;

    void Awake()
    {
        Instance = this;
        Hide();
    }

    public void Show(PieceComponent piece)
    {
        if (piece == null || piece.data.stats == null)
        {
            Hide();
            return;
        }

        currentTarget = piece; // сохраняем ссылку

        nameText.text = piece.GetDisplayName();
        hpText.text = $"HP: {piece.GetCurrentHealth()}/{piece.GetMaxHealth()}";
        physResText.text = $"PhysRes: {piece.GetPhysicalResistance()}%";
        magResText.text = $"MagRes: {piece.GetMagicResistance()}%";
        attackText.text = $"Attack: {piece.GetDamage()}";
        manaText.text = $"Mana: {piece.GetCurrentMana()}/{piece.GetMaxMana()}";
        staminaText.text = $"Move: {piece.GetMoveCost()}  |  Attack: {piece.GetAttackCost()}";

        // Получаем runtime-скиллы (источник правды)
        List<SkillSO> runtimeSkills = piece?.Skills != null ? piece.Skills.GetAllSkills() : null;

        // Показываем панель скиллов только если есть хоть один назначенный скилл
        bool hasRuntimeAssigned = runtimeSkills != null && runtimeSkills.Exists(s => s != null);
        skillPanelGroup.SetActive(hasRuntimeAssigned);

        for (int i = 0; i < skillButtons.Count; i++)
        {
            var btn = skillButtons[i];

            // По-умолчанию скрываем кнопку, если нет скилла
            btn.gameObject.SetActive(false);
            btn.onClick.RemoveAllListeners();

            SkillSO skill = null;
            if (hasRuntimeAssigned && i < runtimeSkills.Count)
                skill = runtimeSkills[i];

            if (skill == null)
            {
                // пустой слот — скрываем
                btn.gameObject.SetActive(false);
                continue;
            }

            // есть скилл — показываем кнопку
            btn.gameObject.SetActive(true);

            // Найдём основной label (TextMeshProUGUI) внутри кнопки
            var label = btn.GetComponentInChildren<TextMeshProUGUI>();

            // Получаем кулдаун в ходах (предполагается int)
            int cooldownLeft = 0;
            try
            {
                cooldownLeft = piece.GetSkillCooldown(i);
            }
            catch
            {
                cooldownLeft = 0;
            }

            int manaLeft = 0;
            try
            {
                manaLeft = piece.GetCurrentMana();
            }
            catch
            {
                manaLeft = 0;
            }

            // Цвет подсветки (как было раньше) — помечаем текущую выделенную кнопку зелёной
            ColorBlock colors = btn.colors;
            colors.normalColor = (i == highlightedSkillIndex) ? Color.green : Color.white;
            btn.colors = colors;

            if (cooldownLeft > 0)
            {
                // На кулдауне — показываем число и делаем кнопку неактивной
                if (label != null)
                    label.text = cooldownLeft.ToString();
                btn.interactable = false;

                // Если хотите явную "серую" заливку, можно включить её здесь:
                // var img = btn.GetComponent<Image>(); if (img != null) img.color = Color.gray;
            }
            else if (manaLeft < skill.manaCost)
            {
                if (label != null)
                    label.text = skill.skillName;
                btn.interactable = false;
            }
            else
            {
                // Кулдаун закончился — показываем имя и делаем кнопку активной
                if (label != null)
                    label.text = string.IsNullOrEmpty(skill.skillName) ? skill.name : skill.skillName;
                btn.interactable = true;

                // Навешиваем клик (выбор скилла)
                int index = i;
                btn.onClick.AddListener(() =>
                {
                    PieceMover_NewInput.Instance.SelectSkill(index);
                });
            }

            // Tooltip: сохранить/назначить SkillTooltipHandler.skillData
            var tooltip = btn.GetComponent<SkillTooltipHandler>();
            if (tooltip == null)
                tooltip = btn.gameObject.AddComponent<SkillTooltipHandler>();
            tooltip.skillData = skill;
        }

        int currentSkill = PieceMover_NewInput.Instance.GetSelectedSkillIndex();
        if (currentSkill >= 0)
            HighlightSkillButton(currentSkill);

        panel.SetActive(true);

        // Ultimate (оставляем как есть)
        var ult = piece.GetAssignedUltimateSkill();
        if (ult != null)
        {
            ultimateButton.gameObject.SetActive(true);

            bool isReady = piece.Ultimates.IsReady();
            bool hasMana = true;

            if (ultimateLabel != null)
            {
                ultimateLabel.text = isReady
                    ? ult.skillName
                    : $"{piece.Ultimates.GetCurrentCharge()}/{piece.Ultimates.GetMaxCharge()}";
            }
            else
            {
                Debug.LogWarning("UltimateLabel не назначен в инспекторе!");
            }

            // Проверка типа для маны
            if (ult is AOEUltimateSkillSO aoe)
                hasMana = !aoe.requiresMana || piece.GetCurrentMana() >= aoe.manaCost;
            else if (ult is SingleTargetUltimateSkillSO single)
                hasMana = !single.requiresMana || piece.GetCurrentMana() >= single.manaCost;

            ultimateButton.interactable = isReady && hasMana;

            // Навешиваем клик
            ultimateButton.onClick.RemoveAllListeners();
            ultimateButton.onClick.AddListener(() =>
            {
                PieceMover_NewInput.Instance.EnterUltimateTargeting(piece);
            });

            // Tooltip
            var ut = ultimateButton.GetComponent<SkillTooltipHandler>();
            if (ut == null) ut = ultimateButton.gameObject.AddComponent<SkillTooltipHandler>();
            ut.skillData = ult;
        }
        else
        {
            ultimateButton.gameObject.SetActive(false);
        }
    }

    public void HighlightSkillButton(int index)
    {
        highlightedSkillIndex = index;

        for (int i = 0; i < skillButtons.Count; i++)
        {
            var colors = skillButtons[i].colors;

            if (i == index)
            {
                colors.normalColor = Color.green;
                colors.selectedColor = Color.green;
            }
            else
            {
                colors.normalColor = Color.white;
                colors.selectedColor = Color.white;
            }

            skillButtons[i].colors = colors;
        }
    }

    public void HighlightUltimateButton(bool highlight)
    {
        var colors = ultimateButton.colors;
        if (highlight)
        {
            colors.normalColor = Color.gold;
            colors.selectedColor = Color.gold;
        }
        else
        {
            colors.normalColor = Color.white;
            colors.selectedColor = Color.white;
        }
        ultimateButton.colors = colors;
    }

    public void Hide()
    {
        panel.SetActive(false);
        currentTarget = null;
        HighlightSkillButton(-1); // сброс выделения
        ultimateButton.gameObject.SetActive(false);
    }

    public void Refresh()
    {
        if (panel.activeSelf && currentTarget != null)
            Show(currentTarget);
    }
}
