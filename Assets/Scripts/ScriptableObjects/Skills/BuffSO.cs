using UnityEngine;

[CreateAssetMenu(menuName = "Effects/Buff")]
public class BuffSO : ScriptableObject
{
    [Header("Общее")]
    public Sprite icon;
    public string buffName = "New Buff";
    public int durationTurns = 1;
    [Tooltip("true — это бафф (положительный эффект). false — дебафф.")]
    public bool isPositive = true;

    [Header("Стат-модификаторы (могут быть отрицательными для дебаффов)")]
    public int bonusDamage = 0;
    public int bonusPhysicalRes = 0; // + к физ. резисту (проценты)
    public int bonusMagicRes = 0;    // + к маг. резисту (проценты)
    public int bonusMaxHealth = 0;
    public int bonusManaRegen = 0;

    [Header("Armor pools (опционально) — переносим броню в баффы")]
    [Tooltip("Пул физической брони, который расходуется физическими атаками")]
    public int physicalArmor = 0;
    [Tooltip("Пул магической брони, который расходуется магическими атаками")]
    public int magicalArmor = 0;

    [Header("DOT / HOT")]
    [Tooltip("Положительное значение. Знак эффекта определяется флагом isPositive.")]
    public int tickAmount = 0;
    [Header("DOT type (если tickAmount != 0)")]
    public AttackType tickDamageType = AttackType.Physical;

    [Header("Поведение")]
    [Tooltip("Если true — эффекты урона (DOT) будут игнорировать броню.")]
    public bool bypassArmor = false;

    // Преобразование в runtime-данные
    public BuffData ToBuffData()
    {
        // Берём значения из инспектора и копируем в промежуточные переменные,
        // чтобы корректно обработать isPositive (инвертирование для дебаффов).
        int bd = bonusDamage;
        int bpr = bonusPhysicalRes;
        int bmr = bonusMagicRes;
        int bmh = bonusMaxHealth;
        int bmReg = bonusManaRegen;
        int tick = tickAmount;
        int bpa = physicalArmor;   // <-- используем реальные имена полей
        int bma = magicalArmor;    // <-- используем реальные имена полей
        bool bypass = bypassArmor;

        if (!isPositive)
        {
            // Для дебаффа: трактуем введённые значения как "модули уменьшения" и делаем их отрицательными
            bd = -Mathf.Abs(bd);
            bpr = -Mathf.Abs(bpr);
            bmr = -Mathf.Abs(bmr);
            bpa = -Mathf.Abs(bpa); // если для дебаффа хочешь отрицательные — но для брони логичнее оставлять 0/полож.
            bma = -Mathf.Abs(bma);
            bmh = -Mathf.Abs(bmh);
            bmReg = -Mathf.Abs(bmReg);
            tick = tick == 0 ? 0 : -Mathf.Abs(tick);
        }
        // для isPositive == true оставляем введённые значения без изменения

        return new BuffData
        {
            icon = icon,
            buffName = buffName,
            durationTurns = durationTurns,
            isPositive = isPositive,
            bonusDamage = bd,
            bonusPhysicalRes = bpr,
            bonusMagicRes = bmr,
            bonusMaxHealth = bmh,
            bonusManaRegen = bmReg,
            tickAmount = tick,
            tickDamageType = tickDamageType,
            physicalArmor = bpa,   // <-- возвращаем скорректированные значения
            magicalArmor = bma,
            bypassArmor = bypass
        };
    }

    private void OnValidate()
    {
        if (isPositive)
        {
            // предупреждение, если все поля отрицательны — возможно опечатка
            bool anyPositive = bonusDamage > 0 || bonusMaxHealth > 0 || tickAmount > 0
                               || physicalArmor > 0 || magicalArmor > 0;
            if (!anyPositive)
                Debug.LogWarning($"BuffSO '{name}': isPositive=true, но нет положительных значений. Проверь параметры.");
        }
        else
        {
            // для дебаффа обычно вводят положительные модули — предупреждаем если дизайнер поставил отрицательные
            bool anyNegative = bonusDamage < 0 || bonusMaxHealth < 0 || tickAmount < 0
                               || physicalArmor < 0 || magicalArmor < 0;
            if (anyNegative)
                Debug.LogWarning($"BuffSO '{name}': isPositive=false, но есть отрицательные поля — они будут дополнительно инвертированы.");
        }
    }
}
