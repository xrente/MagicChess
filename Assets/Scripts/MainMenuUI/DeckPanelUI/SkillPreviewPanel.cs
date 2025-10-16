using System;
using System.Text;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Linq;

[RequireComponent(typeof(CanvasGroup))]
public class SkillPreviewPanel : MonoBehaviour
{
    [Header("Root / Visibility")]
    [SerializeField] private GameObject root;             // если null, будет использовать gameObject
    [SerializeField] private CanvasGroup canvasGroup;     // дл€ плавного по€влени€/скрыти€

    [Header("Header")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text typeText;

    [Header("Description")]
    [SerializeField] private TMP_Text descriptionText;

    [Header("Stats")]
    [SerializeField] private TMP_Text manaValue;
    [SerializeField] private TMP_Text effectsValue;
    [SerializeField] private TMP_Text cooldownValue;

    [Header("Area (placeholder)")]
    [SerializeField] private RectTransform areaPreview;   // просто заглушка под визуализацию

    [Header("Actions")]
    [SerializeField] private Button applyButton;
    [SerializeField] private Button cancelButton;

    [Header("Animation settings")]
    [SerializeField] private float inDuration = 0.14f;
    [SerializeField] private float outDuration = 0.12f;
    [SerializeField] private float overshoot = 1.08f; // небольшой "прыжок" при по€влении
    [SerializeField] private float initialScale = 0.92f;

    // текущее состо€ние
    private SkillSO currentSkill;
    private Action onApply;
    private Coroutine runningAnim;

    void Reset()
    {
        root = gameObject;
        canvasGroup = GetComponent<CanvasGroup>();
    }

    void Awake()
    {
        if (root == null) root = gameObject;
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();

        if (applyButton != null) applyButton.onClick.AddListener(OnApplyPressed);
        if (cancelButton != null) cancelButton.onClick.AddListener(() => Hide());

        HideImmediate();

        UIEvents.OnPrimaryPanelChanged += HandlePrimaryPanelChanged;
        UIEvents.OnCloseAllPopups += HandleCloseAllPopups;
    }

    /// <summary>
    /// ѕоказать панель и заполнить данными.
    /// </summary>
    public void Show(SkillSO skill, Action onApply, string statsOverride = null)
    {
        currentSkill = skill;
        this.onApply = onApply;

        // Header
        if (iconImage) iconImage.sprite = skill != null ? skill.icon : null;
        if (nameText) nameText.text = skill != null ? Safe(skill.skillName, skill.name) : "Ч";
        if (typeText) typeText.text = AggregateTypes(skill);

        // Description
        if (descriptionText) descriptionText.text = skill != null ? Safe(skill.description) : string.Empty;

        // Stats
        if (statsOverride != null)
        {
            if (effectsValue) effectsValue.text = statsOverride;
            if (manaValue) manaValue.text = TryGetMana(skill);
            if (cooldownValue) cooldownValue.text = TryGetCooldown(skill);
        }
        else
        {
            if (manaValue) manaValue.text = TryGetMana(skill);
            if (effectsValue) effectsValue.text = TryGetEffectsDetails(skill);
            if (cooldownValue) cooldownValue.text = TryGetCooldown(skill);
        }

        // Area placeholder Ч пока ничего не рисуем
        if (areaPreview) areaPreview.gameObject.SetActive(true);

        //  нопки
        if (applyButton) applyButton.interactable = (skill != null);

        // ѕоказать и анимировать
        root.SetActive(true);
        StartAnimateIn();
    }

    public void Hide()
    {
        // AnimateOut и по завершении скрыть и сбросить состо€ние
        StartAnimateOut(() =>
        {
            root.SetActive(false);
            currentSkill = null;
            onApply = null;
        });
    }

    public void HideImmediate()
    {
        if (runningAnim != null) StopCoroutine(runningAnim);
        runningAnim = null;

        if (canvasGroup) canvasGroup.alpha = 0f;
        var rt = (RectTransform)transform;
        rt.localScale = Vector3.one * initialScale;
        root.SetActive(false);
        currentSkill = null;
        onApply = null;
    }

    /// <summary>
    /// ѕозвол€ет извне заблокировать применение (например, при дубликате).
    /// </summary>
    public void SetApplyEnabled(bool enabled, string tooltip = null)
    {
        if (applyButton) applyButton.interactable = enabled;
        // при желании можно показать tooltip/подсказку на кнопке
    }

    // ¬нешний вызов Ч применить сразу (например ConfirmSelection)
    public void ConfirmApplyFromOutside()
    {
        if (currentSkill == null) return;
        // анимируем закрытие, затем вызываем apply callback
        StartAnimateOut(() =>
        {
            onApply?.Invoke();
            root.SetActive(false);
            currentSkill = null;
            onApply = null;
        });
    }

    private void OnApplyPressed()
    {
        // стандартное поведение: закрыть и вызвать onApply
        StartAnimateOut(() =>
        {
            onApply?.Invoke();
            root.SetActive(false);
            currentSkill = null;
            onApply = null;
        });
    }

    // ----- Animation helpers similar to PieceDetailsPanel's AnimateIn/AnimateOut -----

    private void StartAnimateIn()
    {
        if (runningAnim != null) StopCoroutine(runningAnim);
        runningAnim = StartCoroutine(AnimateInCoroutine());
    }

    private void StartAnimateOut(Action onComplete)
    {
        if (runningAnim != null) StopCoroutine(runningAnim);
        runningAnim = StartCoroutine(AnimateOutCoroutine(onComplete));
    }

    private IEnumerator AnimateInCoroutine()
    {
        float t = 0f;
        float dur = Mathf.Max(0.0001f, inDuration);
        // initial setup
        if (canvasGroup) canvasGroup.alpha = 0f;
        var rt = (RectTransform)transform;
        rt.localScale = Vector3.one * initialScale;

        // animate alpha 0 -> 1 and scale initial -> overshoot -> 1
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = t / dur;
            float alpha = Mathf.SmoothStep(0f, 1f, k);
            if (canvasGroup) canvasGroup.alpha = alpha;

            // scale with a small ease-out overshoot
            float scale = Mathf.SmoothStep(initialScale, overshoot, k);
            rt.localScale = Vector3.one * scale;

            yield return null;
        }

        // settle to exact final values with small bounce back
        float settleDur = dur * 0.25f;
        float sT = 0f;
        while (sT < settleDur)
        {
            sT += Time.unscaledDeltaTime;
            float kk = sT / settleDur;
            float scale = Mathf.Lerp(overshoot, 1f, kk);
            var alpha = 1f;
            if (canvasGroup) canvasGroup.alpha = alpha;
            rt.localScale = Vector3.one * scale;
            yield return null;
        }

        // ensure final
        if (canvasGroup) canvasGroup.alpha = 1f;
        rt.localScale = Vector3.one;
        runningAnim = null;
    }

    private IEnumerator AnimateOutCoroutine(Action onComplete)
    {
        float t = 0f;
        float dur = Mathf.Max(0.0001f, outDuration);
        var rt = (RectTransform)transform;
        float startScale = rt.localScale.x;
        float startAlpha = canvasGroup ? canvasGroup.alpha : 1f;

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = t / dur;
            float alpha = Mathf.SmoothStep(startAlpha, 0f, k);
            if (canvasGroup) canvasGroup.alpha = alpha;

            float scale = Mathf.SmoothStep(startScale, initialScale * 0.88f, k); // немного уменьшить при выходе
            rt.localScale = Vector3.one * scale;

            yield return null;
        }

        if (canvasGroup) canvasGroup.alpha = 0f;
        rt.localScale = Vector3.one * initialScale * 0.88f;

        runningAnim = null;
        onComplete?.Invoke();
    }

    // ----- helpers -----

    private static string Safe(string a, string fallback = "")
        => string.IsNullOrEmpty(a) ? fallback : a;

    private static string TryGetMana(SkillSO skill)
    {
        if (skill == null) return "Ч";
        var t = skill.GetType();

        var f = t.GetField("manaCost") ?? t.GetField("mana");
        if (f != null)
        {
            var v = f.GetValue(skill);
            return v != null ? v.ToString() : "0";
        }
        var p = t.GetProperty("ManaCost") ?? t.GetProperty("Mana");
        if (p != null)
        {
            var v = p.GetValue(skill, null);
            return v != null ? v.ToString() : "0";
        }
        return "0";
    }

    private static string TryGetCooldown(SkillSO skill)
    {
        if (skill == null) return "Ч";
        var t = skill.GetType();

        var f = t.GetField("cooldownTurns") ?? t.GetField("cooldown");
        if (f != null)
        {
            var v = f.GetValue(skill);
            return v != null ? v.ToString() : "0";
        }
        var p = t.GetProperty("CooldownTurns") ?? t.GetProperty("Cooldown");
        if (p != null)
        {
            var v = p.GetValue(skill, null);
            return v != null ? v.ToString() : "0";
        }
        return "0";
    }

    private static string TryGetEffectsDetails(SkillSO skill)
    {
        if (skill == null) return "";

        var sb = new StringBuilder();

        // 1) ѕодробности по каждому эффекту (Buff/Damage/Heal)
        if (skill.effects != null && skill.effects.Count > 0)
        {
            foreach (var effect in skill.effects)
            {
                if (effect == null) continue;

                // Buff / Debuff
                if (effect is BuffEffect be && be.buff != null)
                {
                    sb.AppendLine(DescribeBuff(be.buff));
                    continue;
                }

                // Damage
                if (effect is DamageEffect de)
                {
                    sb.AppendLine($"Х ”рон: {de.damageAmount}");
                    continue;
                }

                // Heal
                if (effect is HealEffect he)
                {
                    sb.AppendLine($"Х Ћечение: {he.healAmount}");
                    continue;
                }

                // ‘олбэк дл€ неизвестных эффектов
                sb.AppendLine($"Х Ёффект: {effect.GetType().Name}");
            }
        }

        // 2) ƒополнительно Ч если у скилла есть пол€ radius/range Ч добавим их
        var t = skill.GetType();
        var fRadius = t.GetField("radius") ?? t.GetField("range");
        if (fRadius != null)
        {
            var v = fRadius.GetValue(skill);
            if (v != null) sb.AppendLine($"Х –адиус: {v}");
        }

        // ”бираем лишний перевод строки в конце
        var result = sb.ToString().TrimEnd();
        return string.IsNullOrEmpty(result) ? "" : result;
    }

    /// <summary>
    /// —обирает строку описани€ дл€ BuffSO аналогично SkillTooltipUI.DescribeBuff.
    /// </summary>
    private static string DescribeBuff(BuffSO buffSO)
    {
        if (buffSO == null) return "";

        var data = buffSO.ToBuffData();
        var parts = new System.Collections.Generic.List<string>();

        if (data.bonusDamage != 0) parts.Add($"урон {Signed(data.bonusDamage)}");
        if (data.bonusPhysicalRes != 0) parts.Add($"физ. резист {Signed(data.bonusPhysicalRes)}%");
        if (data.bonusMagicRes != 0) parts.Add($"маг. резист {Signed(data.bonusMagicRes)}%");
        if (data.bonusMaxHealth != 0) parts.Add($"макс. HP {Signed(data.bonusMaxHealth)}");
        if (data.bonusManaRegen != 0) parts.Add($"реген маны {Signed(data.bonusManaRegen)}");

        // ўиты (новое)
        if (data.physicalArmor > 0) parts.Add($"физ. щит +{data.physicalArmor}");
        if (data.magicalArmor > 0) parts.Add($"маг. щит +{data.magicalArmor}");

        if (data.tickAmount != 0)
        {
            if (data.isPositive)
                parts.Add($"HOT +{data.tickAmount}/ход");
            else
            {
                string dot = $"DOT {Mathf.Abs(data.tickAmount)}/ход";
                if (data.bypassArmor) dot += " (игнор. брони)";
                parts.Add(dot);
            }
        }

        parts.Add($"длительность: {data.durationTurns}");

        string kind = data.isPositive ? "Ѕафф" : "ƒебафф";
        return $"Х {kind}: {string.Join(", ", parts)}";
    }

    private static string Signed(int v) => v > 0 ? $"+{v}" : v.ToString();

    /// <summary>
    /// јналог AggregateTypes из SkillTooltipUI Ч собирает лейблы по эффектам (Buff / Damage / Heal и т.д.).
    /// </summary>
    private static string AggregateTypes(SkillSO skill)
    {
        if (skill.effects == null || skill.effects.Count == 0) return "";

        var labels = new System.Collections.Generic.List<string>();

        foreach (var e in skill.effects)
        {
            if (e == null) continue;

            if (e is BuffEffect be && be.buff != null)
            {
                labels.Add(be.buff.isPositive ? "Buff" : "Debuff");
            }
            else if (e is DamageEffect) labels.Add("Damage");
            else if (e is HealEffect) labels.Add("Heal");
            else labels.Add("Effect");
        }

        return string.Join(" + ", labels.Distinct());
    }

    void OnDestroy()
    {
        UIEvents.OnPrimaryPanelChanged -= HandlePrimaryPanelChanged;
        UIEvents.OnCloseAllPopups -= HandleCloseAllPopups;
    }

    private void HandlePrimaryPanelChanged(string activePanelName)
    {
        if (gameObject.activeInHierarchy)
            Hide(); // или HideImmediate() если нужно мгновенно
    }

    private void HandleCloseAllPopups()
    {
        if (gameObject.activeInHierarchy)
            Hide();
    }
}
