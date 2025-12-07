using System;
using System.Collections.Generic;
using UnityEngine;

public class SkillHandler : MonoBehaviour
{
    private List<SkillSO> skills = new();
    private List<SkillRuntimeState> cooldownStates = new();

    private PieceComponent owner;

    public void Init(PieceComponent ownerPiece, List<SkillSO> loadedSkills)
    {
        owner = ownerPiece;
        skills = loadedSkills ?? new List<SkillSO>();

        cooldownStates = new List<SkillRuntimeState>();
        foreach (var skill in skills)
        {
            if (skill == null)
            {
                // Пустой слот — добавим пустое состояние (без ошибки)
                cooldownStates.Add(new SkillRuntimeState { remainingCooldown = 0 });
            }
            else
            {
                cooldownStates.Add(new SkillRuntimeState { remainingCooldown = skill.initialCooldown });
            }
        }
    }

    /// <summary>
    /// Обновить список скиллов (например, при загрузке пресета или перекомпоновке).
    /// Попытка сохранить оставшийся кулдаун для тех же самых skillID.
    /// Если skillID у SkillSO отсутствует, сравниваем по имени.
    /// </summary>
    public void UpdateSkills(List<SkillSO> newSkills)
    {
        // Нормализуем
        var newList = newSkills != null ? new List<SkillSO>(newSkills) : new List<SkillSO>();

        // Сохраним старые стейты по ключу (skillID или name)
        var oldMap = new Dictionary<string, int>();
        for (int i = 0; i < Mathf.Min(skills.Count, cooldownStates.Count); i++)
        {
            var s = skills[i];
            if (s == null) continue;
            string key = !string.IsNullOrEmpty(s.skillID) ? s.skillID : s.name;
            if (!oldMap.ContainsKey(key))
                oldMap[key] = cooldownStates[i].remainingCooldown;
        }

        // Установим новые списки
        skills = newList;

        // Построим новые cooldownStates, пытаясь восстановить из oldMap
        cooldownStates = new List<SkillRuntimeState>();
        foreach (var s in skills)
        {
            int restored = 0;
            if (s != null)
            {
                string key = !string.IsNullOrEmpty(s.skillID) ? s.skillID : s.name;
                if (oldMap.TryGetValue(key, out var rem)) restored = rem;
            }

            // Если нет restore — используем initialCooldown (или 0/по желанию)
            int starting = restored > 0 ? restored : (s != null ? s.initialCooldown : 0);

            cooldownStates.Add(new SkillRuntimeState { remainingCooldown = starting });
        }
    }

    public bool TryUse(int index, Vector2Int target, TileComponent[,] board)
    {
        if (GameSettings.Instance != null && !GameSettings.Instance.enableSkills)
        {
            var s = (index >= 0 && index < skills.Count) ? skills[index] : null;
            LoggerManager.Instance?.LogWarning($"Attempted use of skill '{s?.GetDisplayName() ?? "null"}' but skills are disabled.");
            return false;
        }

        if (index < 0 || index >= skills.Count)
            return false;

        SkillSO skill = skills[index];
        if (skill == null) return false; // пустой слот — нельзя использовать

        SkillRuntimeState state = cooldownStates[index];

        if (owner.GetCurrentMana() < skill.manaCost)
            return false;

        if (state.remainingCooldown > 0)
            return false;

        // --- restrict by owner's attack pattern as well (safety net) ---
        if (owner != null && owner.data != null && owner.data.attackPattern != null)
        {
            var atkTiles = owner.data.attackPattern.GetAttackableTiles(owner.boardPosition, board, owner.team, skills[index].canTargetSelf);
            if (atkTiles == null || !atkTiles.Exists(go =>
            {
                if (go == null) return false;
                var tc = go.GetComponent<TileComponent>();
                return tc != null && tc.boardPosition == target;
            }))
            {
                return false;
            }
        }

        // ------- НОВАЯ ПРЕДВАРИТЕЛЬНАЯ ВАЛИДАЦИЯ (ВАЖНО: до списания маны) -------
        var affectedTiles = skill.GetAffectedTiles(target, board, owner);
        if (affectedTiles == null)
            return false;

        // Для каждого эффекта проверяем, не попадает ли он на недопустимую цель.
        foreach (var effect in skill.effects)
        {
            if (effect is BuffEffect buffEffect)
            {
                var buffDataSO = buffEffect.buff;
                if (buffDataSO == null) continue;

                bool isPositive = buffDataSO.isPositive;

                foreach (var tile in affectedTiles)
                {
                    if (tile == null) continue;

                    var pieceGO = tile.currentPiece;
                    if (pieceGO == null) continue;

                    var targetPiece = pieceGO.GetComponent<PieceComponent>();
                    if (targetPiece == null) continue;

                    if (isPositive)
                    {
                        if (targetPiece.team != owner.team)
                        {
                            LoggerManager.Instance?.LogWarning($"[SkillHandler] Прервано применение '{skill.GetDisplayName()}': бафф '{buffDataSO.buffName}' нельзя применять к противнику {targetPiece.GetDisplayName()}.");
                            return false;
                        }
                        if (targetPiece == owner && !skill.canTargetSelf)
                        {
                            LoggerManager.Instance?.LogWarning($"[SkillHandler] Прервано применение '{skill.GetDisplayName()}': скилл не позволяет таргет на себя.");
                            return false;
                        }
                    }
                    else
                    {
                        if (targetPiece.team == owner.team)
                        {
                            LoggerManager.Instance?.LogWarning($"[SkillHandler] Прервано применение '{skill.GetDisplayName()}': дебафф '{buffDataSO.buffName}' нельзя применять к союзнику {targetPiece.GetDisplayName()}.");
                            return false;
                        }
                    }
                } // foreach tile
            } // if BuffEffect
        } // foreach effect

        // Если до сюда дошли — все проверки пройдены. Теперь можно списать ману и установить кулдаун.
        owner.SpendMana(skill.manaCost);

        // ставим кулдаун немедленно, чтобы скилл нельзя было запустить ещё раз во время анимации
        state.remainingCooldown = skill.cooldownTurns;

        // --- Теперь: либо запускаем визуал + отложенный Execute, либо делаем Execute сразу ---
        // Получаем привязанный визуальный профиль (SkillProfile) — предположим, что у SkillSO есть поле visualProfile
        var visual = skill.visualProfile; // добавь это поле в SkillSO, если ещё нет

        // определяем targetTile
        var targetTile = board[target.x, target.y];

        // callback — в момент triggerHit выполнится реальная игровая логика
        Action onEffect = () =>
        {
            // Выполняем действие скилла (как раньше)
            skill.Execute(target, board, owner);
        };

        // если есть визуал и animator — запускаем PlaySkill с передачей targetTile
        if (visual != null && owner != null && owner.attackAnimator != null)
        {
            Vector3 targetPos = targetTile.transform.position + Vector3.up * owner.attackAnimator.tileYOffset;

            owner.attackAnimator.FaceTarget(targetPos, instant: false); // instant для резких атак
            owner.attackAnimator.PlaySkill(targetTile, onEffect, visual, owner.gameObject);
        }
        else
        {
            // fallback — если визуала или animator нет — выполняем немедленно
            skill.Execute(target, board, owner);
        }

        return true;
    }

    public bool CanUse(int index, Vector2Int targetPos, TileComponent[,] board)
    {
        // если глобально отключено — ни один скилл не доступен
        if (GameSettings.Instance != null && !GameSettings.Instance.enableSkills)
            return false;

        if (index < 0 || index >= skills.Count) return false;
        SkillSO skill = skills[index];
        if (skill == null) return false;

        // Проверка манны и кулдауна
        if (owner.GetCurrentMana() < skill.manaCost) return false;
        if (GetSkillCooldown(index) > 0) return false;

        // --- enforce: castPos must be inside owner's attack pattern (if it has one) ---
        if (owner != null && owner.data != null && owner.data.attackPattern != null)
        {
            var atkTiles = owner.data.attackPattern.GetAttackableTiles(owner.boardPosition, board, owner.team, skill.canTargetSelf);
            bool castAllowed = atkTiles != null && atkTiles.Exists(go =>
            {
                if (go == null) return false;
                var tc = go.GetComponent<TileComponent>();
                return tc != null && tc.boardPosition == targetPos;
            });

            if (!castAllowed) return false;
        }

        // Проверка, что при касте по targetPos есть поражаемые тайлы
        var affected = skill.GetAffectedTiles(targetPos, board, owner);
        if (affected == null || affected.Count == 0) return false;

        // Проверки целевых команд (аллигей/враги) — можно расширять по потребностям
        // (опционально — проверяем, что в affected есть хотя бы одна валидная цель/юнит)
        bool hasValidTarget = false;
        foreach (var t in affected)
        {
            if (t == null) continue;
            if (t.currentPiece == null) continue;
            var pc = t.currentPiece.GetComponent<PieceComponent>();
            if (pc == null) continue;
            // если навык наносит вред — цель должна быть враждебной; если бафф — союзной
            if (skill.IsDamageOrDebuff()) // реализуй/замени на реальную проверку
            {
                if (pc.team != owner.team) { hasValidTarget = true; break; }
            }
            else // бафф/хил
            {
                if (pc.team == owner.team) { hasValidTarget = true; break; }
            }
        }
        if (!hasValidTarget) return false;

        return true;
    }

    public bool TryUseSkill(SkillSO skill, Vector2Int target, TileComponent[,] board)
    {
        if (GameSettings.Instance != null && !GameSettings.Instance.enableSkills)
        {
            LoggerManager.Instance?.LogWarning($"Attempted use of skill '{skill?.GetDisplayName() ?? "null"}' but skills are disabled.");
            return false;
        }

        if (skill == null) return false;
        // Найдём индекс
        int idx = skills.IndexOf(skill);
        if (idx < 0) return false;
        return TryUse(idx, target, board);
    }

    public void TickCooldowns()
    {
        foreach (var state in cooldownStates)
        {
            if (state.remainingCooldown > 0)
                state.remainingCooldown--;
        }
    }

    public int GetSkillCooldown(int index)
    {
        if (index < 0 || index >= cooldownStates.Count)
            return 0;

        return cooldownStates[index].remainingCooldown;
    }

    public List<SkillSO> GetAllSkills()
    {
        // Возвращаем копию, чтобы никто не мутировал внутренний список напрямую
        return new List<SkillSO>(skills);
    }


    public class SkillRuntimeState
    {
        public int remainingCooldown = 0;
    }
}
