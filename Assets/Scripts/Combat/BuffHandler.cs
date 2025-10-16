using System.Collections.Generic;
using UnityEngine;

public class BuffHandler
{
    public struct BuffStats
    {
        public int bonusDamage;
        public int bonusPhysicalRes;
        public int bonusMagicRes;
        public int bonusMaxHealth;
        public int bonusManaRegen;

        public int physicalArmor;        // current
        public int magicalArmor;         // current
        public int physicalArmorMax;     // max
        public int magicalArmorMax;      // max

        public static BuffStats operator +(BuffStats a, BuffStats b)
        {
            return new BuffStats
            {
                bonusDamage = a.bonusDamage + b.bonusDamage,
                bonusPhysicalRes = a.bonusPhysicalRes + b.bonusPhysicalRes,
                bonusMagicRes = a.bonusMagicRes + b.bonusMagicRes,
                bonusMaxHealth = a.bonusMaxHealth + b.bonusMaxHealth,
                bonusManaRegen = a.bonusManaRegen + b.bonusManaRegen,
                physicalArmor = a.physicalArmor + b.physicalArmor,
                magicalArmor = a.magicalArmor + b.magicalArmor,
                physicalArmorMax = a.physicalArmorMax + b.physicalArmorMax,
                magicalArmorMax = a.magicalArmorMax + b.magicalArmorMax
            };
        }
    }

    private List<ActiveBuff> activeBuffs = new();

    public class ActiveBuff
    {
        public BuffData data;
        public int remainingTurns;
        public int remPhysicalArmor;
        public int remMagicalArmor;

        public ActiveBuff(BuffData data)
        {
            this.data = data.Clone();
            this.remainingTurns = data.durationTurns;
            remPhysicalArmor = Mathf.Max(0, this.data.physicalArmor);
            remMagicalArmor = Mathf.Max(0, this.data.magicalArmor);
        }

        public void Tick() => remainingTurns--;
        public bool IsExpired => remainingTurns <= 0;
    }

    private PieceComponent owner;

    public BuffHandler(PieceComponent ownerPiece)
    {
        owner = ownerPiece;
    }

    public void AddBuff(BuffData buff, Vector3 worldPos)
    {
        if (buff == null) return;

        var existing = activeBuffs.Find(b => b.data.buffName == buff.buffName);
        if (existing != null)
        {
            // Обновляем длительность и восстанавливаем пулы брони (если бафф даёт броню)
            existing.remainingTurns = buff.durationTurns;
            existing.remPhysicalArmor = Mathf.Max(0, buff.physicalArmor);
            existing.remMagicalArmor = Mathf.Max(0, buff.magicalArmor);

            Debug.Log($"Обновлён эффект: {buff.buffName} на {buff.durationTurns} ходов (броня восстановлена)");
            //FloatingCombatTextManager.Instance?.ShowBuff(worldPos, buff.buffName, buff.isPositive, buff.icon);
            FloatingCombatTextManager2.Instance?.ShowBuff(owner.transform, buff.buffName, buff.isPositive, buff.icon);
            owner.UpdateHealthBar();
            owner.Stats.ClampHealthToEffectiveMax();
            return;
        }

        activeBuffs.Add(new ActiveBuff(buff));
        Debug.Log($"Добавлен эффект: {buff.buffName} на {buff.durationTurns} ходов");
        //FloatingCombatTextManager.Instance?.ShowBuff(worldPos, buff.buffName, buff.isPositive, buff.icon);
        FloatingCombatTextManager2.Instance?.ShowBuff(owner.transform, buff.buffName, buff.isPositive, buff.icon);
        owner.UpdateHealthBar();
        owner.Stats.ClampHealthToEffectiveMax();
    }

    // Вызывается в конце хода
    public void TickAllBuffs()
    {
        var copy = new List<ActiveBuff>(activeBuffs);

        foreach (var ab in copy)
        {
            int tick = ab.data.tickAmount;
            if (tick != 0)
            {
                if (tick > 0)
                {
                    // HOT — лечим через PieceComponent.Heal (он покажет один попап)
                    owner.Heal(tick);
                }
                else
                {
                    // DOT — наносим урон. tick < 0
                    int dmg = -tick;
                    if (ab.data.bypassArmor)
                    {
                        owner.TakePureDamage(dmg);
                    }
                    else
                    {
                        owner.TakeDamageOfType(dmg, ab.data.tickDamageType);
                    }
                }
            }

            ab.Tick();
        }

        bool removed = activeBuffs.RemoveAll(b => b.IsExpired) > 0;
        if (removed)
        {
            owner.UpdateHealthBar();
            owner.Stats.ClampHealthToEffectiveMax();
        }
    }

    public BuffStats GetTotalBonus()
    {
        BuffStats total = new BuffStats();
        foreach (var buff in activeBuffs)
        {
            total.bonusDamage += buff.data.bonusDamage;
            total.bonusPhysicalRes += buff.data.bonusPhysicalRes;
            total.bonusMagicRes += buff.data.bonusMagicRes;
            total.bonusMaxHealth += buff.data.bonusMaxHealth;
            total.bonusManaRegen += buff.data.bonusManaRegen;

            // суммируем текущие и макс пулы брони (для UI)
            total.physicalArmor += buff.remPhysicalArmor;
            total.magicalArmor += buff.remMagicalArmor;
            total.physicalArmorMax += Mathf.Max(0, buff.data.physicalArmor);
            total.magicalArmorMax += Mathf.Max(0, buff.data.magicalArmor);
        }
        return total;
    }

    // в BuffHandler
    // Попытаться поглотить урон из физ. брони, вернуть сколько было поглощено
    public int ConsumePhysicalArmor(int amount)
    {
        if (amount <= 0) return 0;
        int remaining = amount;
        foreach (var ab in activeBuffs)
        {
            if (ab.remPhysicalArmor <= 0) continue;
            int take = Mathf.Min(ab.remPhysicalArmor, remaining);
            ab.remPhysicalArmor -= take;
            remaining -= take;
            if (remaining <= 0) break;
        }
        int absorbed = amount - remaining;
        if (absorbed > 0) owner.UpdateHealthBar();
        return absorbed;
    }

    public int ConsumeMagicalArmor(int amount)
    {
        if (amount <= 0) return 0;
        int remaining = amount;
        foreach (var ab in activeBuffs)
        {
            if (ab.remMagicalArmor <= 0) continue;
            int take = Mathf.Min(ab.remMagicalArmor, remaining);
            ab.remMagicalArmor -= take;
            remaining -= take;
            if (remaining <= 0) break;
        }
        int absorbed = amount - remaining;
        if (absorbed > 0) owner.UpdateHealthBar();
        return absorbed;
    }

    public IReadOnlyList<ActiveBuff> GetAllBuffs() => activeBuffs.AsReadOnly();
}