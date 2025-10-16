using System.Text;
using System.Linq;
using TMPro;
using UnityEngine;

public class SkillTooltipUI : MonoBehaviour
{
    public static SkillTooltipUI Instance;

    public GameObject panel;
    public TextMeshProUGUI nameText;
    public TextMeshProUGUI descriptionText;
    public TextMeshProUGUI detailsText;

    void Awake()
    {
        Instance = this;
        Hide();
    }

    public void Show(SkillSO skill, RectTransform source)
    {
        if (skill == null) return;

        // 1) Название / Тип (агрегируем по всем эффектам)
        string types = AggregateTypes(skill);
        nameText.text = string.IsNullOrEmpty(types)
            ? skill.GetDisplayName()
            : $"{skill.GetDisplayName()} / {types}";

        // Описание из SO как есть (если есть)
        descriptionText.text = string.IsNullOrWhiteSpace(skill.description) ? "" : skill.description;

        // 2–3–4) Mana, подробности по эффектам, кулдаун
        var sb = new StringBuilder();

        // 2) Мана
        sb.AppendLine($"Мана: {skill.manaCost}");

        // 3) Детали по эффектам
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
                    sb.AppendLine($"• Урон: {de.damageAmount}");
                    continue;
                }

                // Heal
                if (effect is HealEffect he)
                {
                    sb.AppendLine($"• Лечение: {he.healAmount}");
                    continue;
                }

                // Фолбэк для неизвестных эффектов (если появятся новые типы)
                sb.AppendLine($"• Эффект: {effect.GetType().Name}");
            }
        }

        // 4) Кулдаун
        if (skill.cooldownTurns > 0)
            sb.AppendLine($"КД: {skill.cooldownTurns}");

        detailsText.text = sb.ToString().TrimEnd();

        // Позиция — справа-сверху от кнопки (как было)
        Vector3[] corners = new Vector3[4];
        source.GetWorldCorners(corners); // 0 = bottom-left, 2 = top-right
        Vector3 anchorPos = corners[2];  // верхний правый угол
        panel.transform.position = anchorPos + new Vector3(65, 80);

        panel.SetActive(true);
    }

    public void Hide()
    {
        panel.SetActive(false);
    }

    // ===== Helpers =====

    private string AggregateTypes(SkillSO skill)
    {
        if (skill.effects == null || skill.effects.Count == 0) return "";

        var labels = new System.Collections.Generic.List<string>();

        foreach (var e in skill.effects)
        {
            if (e == null) continue;

            if (e is BuffEffect be && be.buff != null)
            {
                // Покажем точнее: Buff или Debuff
                labels.Add(be.buff.isPositive ? "Buff" : "Debuff");
            }
            else if (e is DamageEffect) labels.Add("Damage");
            else if (e is HealEffect) labels.Add("Heal");
            else labels.Add("Effect");
        }

        // уникальные + упорядочим стабильно
        return string.Join(" + ", labels.Distinct());
    }

    private string DescribeBuff(BuffSO buffSO)
    {
        var data = buffSO.ToBuffData();
        var parts = new System.Collections.Generic.List<string>();

        // Какие статы меняет
        if (data.bonusDamage != 0) parts.Add($"урон {Signed(data.bonusDamage)}");
        if (data.bonusPhysicalRes != 0) parts.Add($"физ. резист {Signed(data.bonusPhysicalRes)}%");
        if (data.bonusMagicRes != 0) parts.Add($"маг. резист {Signed(data.bonusMagicRes)}%");
        if (data.bonusMaxHealth != 0) parts.Add($"макс. HP {Signed(data.bonusMaxHealth)}");
        if (data.bonusManaRegen != 0) parts.Add($"реген маны {Signed(data.bonusManaRegen)}");

        // Щиты (новое)
        if (data.physicalArmor > 0) parts.Add($"физ. щит +{data.physicalArmor}");
        if (data.magicalArmor > 0) parts.Add($"маг. щит +{data.magicalArmor}");

        // DOT/HOT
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

        // Длительность
        parts.Add($"длительность: {data.durationTurns}");

        string kind = data.isPositive ? "Бафф" : "Дебафф";
        return $"• {kind}: {string.Join(", ", parts)}";
    }

    private string Signed(int v) => v > 0 ? $"+{v}" : v.ToString();
}
