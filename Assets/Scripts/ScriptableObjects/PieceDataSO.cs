using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

[CreateAssetMenu(menuName = "Units/Piece Data")]
public class PieceDataSO : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Уникальный идентификатор юнита. Удобно для сохранений/сопоставлений.")]
    public string pieceID;

    [Header("Main")]
    public string pieceName;
    public PieceType pieceType;
    public Sprite icon;
    public GameObject prefab;

    [Header("Stats container (can be custom SO)")]
    public UnitStatsSO stats; // предполагается, что у тебя есть ScriptableObject с числовыми полями

    [Header("Patterns")]
    public AttackPatternSO attackPattern;
    public MovementPatternSO movementPattern;

    [Header("Skills")]
    public List<SkillSO> possibleSkills = new();
    public List<SkillSO> possibleUltimates = new();

    // ---------------- Helper methods for UI/back-end ----------------

    /// <summary>
    /// Удобный display name.
    /// </summary>
    public string GetDisplayName()
    {
        return string.IsNullOrEmpty(pieceName) ? name : pieceName;
    }

    /// <summary>
    /// Возвращает копию списка доступных активных скиллов (без мутаций исходного SO).
    /// </summary>
    public List<SkillSO> GetAvailableSkills()
    {
        return possibleSkills != null ? new List<SkillSO>(possibleSkills) : new List<SkillSO>();
    }

    /// <summary>
    /// Возвращает список доступных ультимейтов (copy).
    /// </summary>
    public List<SkillSO> GetAvailableUltimates()
    {
        return possibleUltimates != null ? new List<SkillSO>(possibleUltimates) : new List<SkillSO>();
    }

    /// <summary>
    /// Возвращает дефолтную ульту (первый элемент possibleUltimates) или null.
    /// </summary>
    public SkillSO GetDefaultUltimate()
    {
        var list = GetAvailableUltimates();
        return (list != null && list.Count > 0) ? list[0] : null;
    }

    // --- Универсальные геттеры статистик ---
    // Мы не знаем точных имён полей в UnitStatsSO, поэтому пытаемся безопасно прочитать
    // популярные имена полей/свойств. Это даёт устойчивость при разной структуре UnitStatsSO.
    // Если у тебя в UnitStatsSO есть чёткие имена (например maxHP, damage, armor, mana, moveCost, attackCost),
    // то можно обращаться напрямую (и удалить рефлексию).

    private int GetStatAsInt(params string[] candidateNames)
    {
        if (stats == null) return 0;

        Type t = stats.GetType();

        // Сначала ищем публичные поля
        foreach (var name in candidateNames)
        {
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null)
            {
                var val = f.GetValue(stats);
                if (val is int i) return i;
                if (val is float fval) return Mathf.RoundToInt(fval);
                try { return Convert.ToInt32(val); } catch { }
            }

            // затем свойства
            var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null)
            {
                var val = p.GetValue(stats);
                if (val is int i2) return i2;
                if (val is float fval2) return Mathf.RoundToInt(fval2);
                try { return Convert.ToInt32(val); } catch { }
            }
        }

        // не нашли — возвращаем 0
        return 0;
    }

    public int GetHP()
    {
        return GetStatAsInt("maxHealth", "maxhealth", "maxHP", "MaxHP", "hp", "HP", "health", "Health");
    }

    public int GetDamage()
    {
        return GetStatAsInt("damage", "Damage", "dmg", "Dmg", "attack", "Attack");
    }

    public int GetPhysicalResistance()
    {
        return GetStatAsInt("physicalResistance", "physRes", "physical_res");
    }

    public int GetMagicResistance()
    {
        return GetStatAsInt("magicResistance", "magicRes", "magical_res");
    }

    public int GetMana()
    {
        return GetStatAsInt("maxMana", "maxmana", "maxMP", "maxMp", "mana", "Mana", "mp", "MP");
    }

    public int GetMoveCost()
    {
        return GetStatAsInt("moveCost", "MoveCost", "movementCost", "MovementCost", "move_cost");
    }

    public int GetAttackCost()
    {
        return GetStatAsInt("attackCost", "AttackCost", "attack_cost");
    }

    // Удобные методы для UI, возвращающие строку (например, если значение 0 — вернуть "-")
    public string GetHPString(string emptyFallback = "-")
    {
        int v = GetHP();
        return v > 0 ? v.ToString() : emptyFallback;
    }

    public string GetDamageString(string emptyFallback = "-")
    {
        int v = GetDamage();
        return v > 0 ? v.ToString() : emptyFallback;
    }

    public string GetResistancesString(string emptyFallback = "-")
    {
        int p = GetPhysicalResistance();
        int m = GetMagicResistance();
        if (p == 0 && m == 0) return emptyFallback;
        return $"Phys: {p}%  |  Mag: {m}%";
    }

    public string GetManaString(string emptyFallback = "-")
    {
        int v = GetMana();
        return v > 0 ? v.ToString() : emptyFallback;
    }

    public string GetMoveCostString(string emptyFallback = "-")
    {
        int v = GetMoveCost();
        return v > 0 ? v.ToString() : emptyFallback;
    }

    public string GetAttackCostString(string emptyFallback = "-")
    {
        int v = GetAttackCost();
        return v > 0 ? v.ToString() : emptyFallback;
    }
}
