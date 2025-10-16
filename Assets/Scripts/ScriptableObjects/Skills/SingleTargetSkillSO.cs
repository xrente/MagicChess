using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Skills/Skill/Single Target Skill")]
public class SingleTargetSkillSO : SkillSO
{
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
}