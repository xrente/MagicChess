using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Patterns/Attack/Spear")]
public class SpearAttackPatternSO : AttackPatternSO
{
    public override List<GameObject> GetAttackableTiles(Vector2Int pos, TileComponent[,] board, int team, bool includeSelf = false)
    {
        List<GameObject> result = new();
        Vector2Int[] straight = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        Vector2Int[] diagonal = {
            new Vector2Int(1,1), new Vector2Int(-1,1),
            new Vector2Int(1,-1), new Vector2Int(-1,-1)
        };

        // если нужно Ч добавить центральную клетку
        if (includeSelf && IsInsideBoard(pos, board))
        {
            var centerTile = board[pos.x, pos.y];
            if (centerTile != null)
                result.Add(centerTile.gameObject);
        }

        // ѕр€мые направлени€ Ч 2 клетки
        foreach (var dir in straight)
        {
            for (int i = 1; i <= 2; i++)
            {
                Vector2Int target = pos + dir * i;
                if (IsInsideBoard(target, board))
                    result.Add(board[target.x, target.y].gameObject);
            }
        }

        // ƒиагонали Ч только 1 клетка
        foreach (var dir in diagonal)
        {
            Vector2Int target = pos + dir;
            if (IsInsideBoard(target, board))
                result.Add(board[target.x, target.y].gameObject);
        }

        return result;
    }

    private bool IsInsideBoard(Vector2Int pos, TileComponent[,] board)
    {
        return pos.x >= 0 && pos.x < board.GetLength(0) &&
               pos.y >= 0 && pos.y < board.GetLength(1);
    }
}