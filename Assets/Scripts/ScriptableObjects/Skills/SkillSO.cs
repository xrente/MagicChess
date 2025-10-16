using System.Collections.Generic;
using UnityEngine;
using System.Linq;

/// <summary>
/// Базовый ScriptableObject для скиллов.
/// Добавлено поле skillID для удобной сериализации/поиска.
/// </summary>
public abstract class SkillSO : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Уникальный идентификатор скилла. Удобно использовать при сохранении/загрузке (PlayerPrefs/JSON).")]
    public string skillID;

    [Header("Display")]
    public string skillName;
    [TextArea] public string description;
    public Sprite icon;

    [Header("Visual / Animation")]
    [Tooltip("Связанный визуальный профиль (SkillProfile) — VFX шаги и override controller.")]
    public SkillProfile visualProfile;

    [Header("Боевые параметры")]
    public int manaCost = 1;
    public int cooldownTurns = 0;
    public int initialCooldown = 0;

    [Header("Доп. параметры")]
    [SerializeField] public bool canTargetSelf = false;

    [Header("Эффекты")]
    [SerializeReference]
    public List<SkillEffect> effects = new(); // Поддержка разных эффектов

    [Header("AI")]
    [Tooltip("Разрешено ли использовать этот скилл ИИ")]
    public bool allowAI = false;
    public bool isUltimate = false;

    [Tooltip("Приоритет для ИИ. Чем выше, тем раньше ИИ попытается применить скилл.")]
    public int aiPriority = 0;

    /// <summary>
    /// Возвращает список тайлов, на которые скилл будет воздействовать при целевом клике.
    /// Реализуется в конкретных наследниках.
    /// </summary>
    public abstract List<TileComponent> GetAffectedTiles(Vector2Int targetPos, TileComponent[,] board, PieceComponent user);

    /// <summary>
    /// Выполняет применение эффектов на целевые тайлы (вызов effect.Apply для каждого таргета).
    /// </summary>
    public virtual void Execute(Vector2Int targetPos, TileComponent[,] board, PieceComponent user)
    {
        var targets = GetAffectedTiles(targetPos, board, user);
        if (targets == null) return;

        foreach (var tile in targets)
        {
            if (tile == null) continue;
            foreach (var effect in effects)
            {
                effect?.Apply(tile, user, this);
            }
        }
    }

    /// <summary>
    /// Удобный метод для UI — короткое отображаемое имя (fallback на asset name).
    /// </summary>
    public string GetDisplayName()
    {
        return string.IsNullOrEmpty(skillName) ? name : skillName;
    }
    /// <summary>
    /// Возвращает true если скилл наносит урон или накладывает дебафы.
    /// Используется для разделения "оффенсивных" и "пользовательских/баффовых" скиллов в AI/CanUse.
    /// </summary>
    public virtual bool IsDamageOrDebuff()
    {
        if (effects == null || effects.Count == 0) return false;

        foreach (var effect in effects)
        {
            if (effect == null) continue;

            // Если есть класс для урона — считаем как оффенсивный
            if (effect is DamageEffect) return true;

            // Если эффект — BuffEffect и сам BuffSO помечен как отрицательный (debuff)
            if (effect is BuffEffect buffEffect)
            {
                var buffSO = buffEffect.buff;
                if (buffSO != null && !buffSO.isPositive) return true;
            }

            // Другие типы эффектов можно добавить сюда при необходимости:
            // e.g. if (effect is DamageOverTimeEffect) return true;
        }

        return false;
    }

    /// <summary>
    /// По-умолчанию скиллы не имеют ограниченного макс. радиуса.
    /// Переопредели в наследниках, если нужен лимит дальности кастования.
    /// </summary>
    public virtual bool HasMaxRange()
    {
        return false;
    }

    /// <summary>
    /// Если HasMaxRange() == true, возвращает максимальную дистанцию (в клетках) для кастования.
    /// Переопредели в наследниках при необходимости.
    /// </summary>
    public virtual int GetMaxRange()
    {
        return 0;
    }

}
