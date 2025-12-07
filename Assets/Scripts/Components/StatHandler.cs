using System;
using UnityEngine;

public class StatHandler : MonoBehaviour
{
    private int currentHealth;
    private int currentMana;

    private PieceComponent piece;

    // Базовые характеристики из SO
    private int maxHealth;
    private int maxMana;

    // Резисты (проценты)
    private int physicalResistance;
    private int magicResistance;

    public void Init(PieceComponent owner, UnitStatsSO stats)
    {
        piece = owner;

        maxHealth = stats.maxHealth;
        maxMana = stats.maxMana;

        physicalResistance = stats.physicalResistance;
        magicResistance = stats.magicResistance;

        currentHealth = maxHealth;
        currentMana = maxMana;
    }

    public int GetCurrentHealth() => currentHealth;
    public int GetMaxHealth()
    {
        int bonusMax = piece?.Buffs != null ? piece.Buffs.GetTotalBonus().bonusMaxHealth : 0;
        return maxHealth + bonusMax;
    }

    public int GetPhysicalResistance()
    {
        int bonus = piece?.Buffs != null ? piece.Buffs.GetTotalBonus().bonusPhysicalRes : 0;
        return physicalResistance + bonus;
    }

    public int GetMagicResistance()
    {
        int bonus = piece?.Buffs != null ? piece.Buffs.GetTotalBonus().bonusMagicRes : 0;
        return magicResistance + bonus;
    }

    public int GetCurrentMana() => currentMana;
    public int GetMaxMana() => maxMana;

    public event Action<int, int> OnHealthChanged;
    public event Action OnDeath;

    public void SpendMana(int amount)
    {
        currentMana = Mathf.Max(0, currentMana - amount);
    }

    public void RestoreMana(int amount)
    {
        currentMana = Mathf.Min(maxMana, currentMana + amount);
    }

    // Старый метод оставляем, но перенаправляем на общий обработчик (физический тип по-умолчанию)
    public void TakeDamage(int amount, int armorBonus = 0)
    {
        TakeDamageByType(amount, AttackType.Physical);
    }

    // Общая точка нанесения урона с учётом типа
    public void TakeDamageByType(int amount, AttackType type, int armorBonus = 0)
    {
        if (amount <= 0) return;

        int prevHP = currentHealth;
        int damageToHP = 0;

        switch (type)
        {
            case AttackType.Physical:
                {
                    // сначала поглощение физической бронёй из баффов
                    int absorbed = piece?.Buffs != null ? piece.Buffs.ConsumePhysicalArmor(amount) : 0;
                    int remaining = amount - absorbed;
                    if (remaining > 0)
                    {
                        // применяем физ. резист
                        damageToHP = Mathf.RoundToInt(remaining * (100 - physicalResistance) / 100f);
                    }
                    break;
                }

            case AttackType.Magical:
                {
                    // сначала поглощение магической бронёй из баффов
                    int absorbed = piece?.Buffs != null ? piece.Buffs.ConsumeMagicalArmor(amount) : 0;
                    int remaining = amount - absorbed;
                    if (remaining > 0)
                    {
                        damageToHP = Mathf.RoundToInt(remaining * (100 - magicResistance) / 100f);
                    }
                    break;
                }

            case AttackType.Pure:
                // чистый урон игнорирует все брони/резисты
                damageToHP = amount;
                break;
        }

        damageToHP = Mathf.Max(0, damageToHP);
        currentHealth -= damageToHP;

        Debug.Log($"{piece.GetDisplayName()} получил {damageToHP} урона (тип: {type})");

        if (currentHealth <= 0)
        {
            OnDeath?.Invoke();
            piece.Die();
            return;
        }

        OnHealthChanged?.Invoke(currentHealth, GetMaxHealth());
    }

    public void TakePureDamage(int amount)
    {
        currentHealth -= amount;
        Debug.Log($"{piece.GetDisplayName()} получил {amount} прямого урона (игнор брони)");

        if (currentHealth <= 0)
        {
            piece.Die();
            return;
        }

        OnHealthChanged?.Invoke(currentHealth, GetMaxHealth());
    }

    public void Heal(int amount)
    {
        int maxHPWithBuff = GetMaxHealth();

        int healed = Mathf.Min(amount, maxHPWithBuff - currentHealth);
        if (healed <= 0) return;

        currentHealth += healed;
        OnHealthChanged?.Invoke(currentHealth, maxHPWithBuff);

        LoggerManager.Instance.LogAction($"{piece.GetDisplayName()} восстановил {healed} HP");
    }

    public void ClampHealthToEffectiveMax()
    {
        int eff = GetMaxHealth();
        if (currentHealth > eff)
        {
            currentHealth = eff;
            OnHealthChanged?.Invoke(currentHealth, eff);
        }
    }
}
