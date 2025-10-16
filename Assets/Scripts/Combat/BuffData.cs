using UnityEngine;

[System.Serializable]
public class BuffData
{
    public Sprite icon;
    public string buffName;
    public int durationTurns = 1;
    public bool isPositive = true; // true = бафф / лечение; false = дебафф / урон

    [Header("Параметры")]
    public int bonusDamage = 0;
    public int bonusPhysicalRes = 0;
    public int bonusMagicRes = 0;
    public int bonusMaxHealth = 0;
    public int bonusManaRegen = 0;
    public int physicalArmor;
    public int magicalArmor;

    [Header("DOT/HOT")]
    [Tooltip("Положительное значение. Знак эффекта определяется флагом isPositive.")]
    public int tickAmount = 0;
    public AttackType tickDamageType = AttackType.Physical;

    [Header("Поведение")]
    public bool bypassArmor = false; // если true — при DOT игнорирует броню

    public BuffData Clone()
    {
        return new BuffData
        {
            icon = icon,
            buffName = buffName,
            durationTurns = durationTurns,
            bonusDamage = bonusDamage,
            bonusPhysicalRes = bonusPhysicalRes,
            bonusMagicRes = bonusMagicRes,
            bonusMaxHealth = bonusMaxHealth,
            bonusManaRegen = bonusManaRegen,
            physicalArmor = physicalArmor,
            magicalArmor = magicalArmor,
            tickDamageType = tickDamageType,
            tickAmount = tickAmount,
            isPositive = isPositive,
            bypassArmor = bypassArmor
        };
    }
}