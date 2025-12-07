using UnityEngine;

public class UltimateHandler : MonoBehaviour
{
    private int currentCharge = 0;
    private PieceComponent owner;
    private SkillSO ultimate; // может быть любой SkillSO

    public void Init(PieceComponent ownerPiece, SkillSO skill)
    {
        owner = ownerPiece;
        ultimate = skill;
        currentCharge = 0;
    }

    public void AddChargeFromHit()
    {
        if (ultimate == null) return;
        if (ultimate is IUltimateSkillInfo u)
            currentCharge = Mathf.Min(currentCharge + u.ChargePerHit, u.MaxCharge);
    }

    public void AddChargeFromBeingHit()
    {
        if (ultimate == null) return;
        if (ultimate is IUltimateSkillInfo u)
            currentCharge = Mathf.Min(currentCharge + u.ChargePerBeingHit, u.MaxCharge);
    }

    public void AddChargeFromTurnEnd()
    {
        if (ultimate == null) return;
        if (ultimate is IUltimateSkillInfo u)
            currentCharge = Mathf.Min(currentCharge + u.ChargePerTurn, u.MaxCharge);
    }

    public bool IsReady()
    {
        if (ultimate is IUltimateSkillInfo u)
            return u.CanBeUsed(owner, currentCharge);
        return false;
    }

    /// <summary>
    /// Быстрая проверка — может ли юнит использовать ульту прямо сейчас.
    /// Учитывает заряд/условия и ману (если ульта требует ману).
    /// </summary>
    public bool CanUse()
    {
        if (!(ultimate is IUltimateSkillInfo u)) return false;

        // Проверка заряда / условий
        if (!u.CanBeUsed(owner, currentCharge)) return false;

        // Если ульта потребляет ману — проверим доступность
        if (u.RequiresMana && owner != null)
        {
            if (owner.GetCurrentMana() < u.ManaCost) return false;
        }

        return true;
    }

    public bool TryUse(Vector2Int targetPos, TileComponent[,] board)
    {
        if (GameSettings.Instance != null && !GameSettings.Instance.enableSkills)
        {
            LoggerManager.Instance?.LogWarning($"Attempt to use ultimate blocked because skills are disabled.");
            return false;
        }

        if (!(ultimate is IUltimateSkillInfo u)) return false;
        if (!u.CanBeUsed(owner, currentCharge)) return false;

        // проверим ману через интерфейс свойства
        if (u.RequiresMana && owner.GetCurrentMana() < u.ManaCost) return false;

        // проверяем, входит ли targetPos в attack pattern владельца (если он задан)
        if (owner != null && owner.data != null && owner.data.attackPattern != null)
        {
            if (ultimate == null) return false;
            var atkTiles = owner.data.attackPattern.GetAttackableTiles(owner.boardPosition, board, owner.team, ultimate.canTargetSelf);
            if (atkTiles == null || !atkTiles.Exists(go =>
            {
                if (go == null) return false;
                var tc = go.GetComponent<TileComponent>();
                return tc != null && tc.boardPosition == targetPos;
            }))
            {
                return false;
            }
        }

        // Предварительная проверка — аналогичная SkillHandler
        var affected = ultimate.GetAffectedTiles(targetPos, board, owner);
        if (affected == null) return false;

        // Проверка каждого эффекта, если это BuffEffect — съём тех же правил
        foreach (var effect in ultimate.effects)
        {
            if (effect is BuffEffect buffEffect)
            {
                var buffDataSO = buffEffect.buff;
                if (buffDataSO == null) continue;
                bool isPositive = buffDataSO.isPositive;

                foreach (var tile in affected)
                {
                    if (tile == null || tile.currentPiece == null) continue;
                    var targetPiece = tile.currentPiece.GetComponent<PieceComponent>();
                    if (targetPiece == null) continue;

                    if (isPositive)
                    {
                        if (targetPiece.team != owner.team) return false;
                        if (targetPiece == owner && !ultimate.canTargetSelf) return false;
                    }
                    else
                    {
                        if (targetPiece.team == owner.team) return false;
                    }
                }
            }
        }

        // Всё чисто — теперь списываем ресурсы и выполняем
        if (u.RequiresMana)
            owner.SpendMana(u.ManaCost);

        ultimate.Execute(targetPos, board, owner);
        currentCharge = 0;
        return true;
    }

    public int GetCurrentCharge() => currentCharge;

    public int GetMaxCharge()
    {
        if (ultimate is IUltimateSkillInfo u) return u.MaxCharge;
        return 100;
    }

    // Возвращает SkillSO ульты (или null)
    public SkillSO GetUltimateSkill()
    {
        return ultimate;
    }
}