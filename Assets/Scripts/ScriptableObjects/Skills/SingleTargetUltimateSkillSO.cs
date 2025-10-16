using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Skills/Ultimate/Single Target Ultimate Skill")]
public class SingleTargetUltimateSkillSO : SkillSO, IUltimateSkillInfo
{
    [Header("Заряд ульты")]
    public int maxCharge = 100;
    public int chargePerHit = 5;
    public int chargePerBeingHit = 2;
    public int chargePerTurn = 25;

    [Header("Мана")]
    public bool requiresMana = true;

    public override List<TileComponent> GetAffectedTiles(Vector2Int targetPos, TileComponent[,] board, PieceComponent user)
    {
        List<TileComponent> result = new();
        if (IsInsideBoard(targetPos, board))
        {
            var tile = board[targetPos.x, targetPos.y];

            // Если клетка содержит юнита-кастера, проверяем флаг canTargetSelf
            if (tile.currentPiece == user && !canTargetSelf)
                return result; // нельзя применить на себя

            result.Add(tile);
        }
        return result;
    }

    private bool IsInsideBoard(Vector2Int pos, TileComponent[,] board)
    {
        return pos.x >= 0 && pos.x < board.GetLength(0) &&
               pos.y >= 0 && pos.y < board.GetLength(1);
    }

    // ======= Реализация интерфейса =======
    public int MaxCharge => maxCharge;
    public int ChargePerHit => chargePerHit;
    public int ChargePerBeingHit => chargePerBeingHit;
    public int ChargePerTurn => chargePerTurn;

    public bool RequiresMana => requiresMana;
    public int ManaCost => manaCost;

    public bool CanBeUsed(Component userComponent, int currentCharge)
    {
        var user = userComponent as PieceComponent;
        if (user == null) return false;
        if (currentCharge < maxCharge) return false;
        if (requiresMana && user.GetCurrentMana() < manaCost) return false;
        return true;
    }
    // =======================================
}