using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(menuName = "Patterns/Attack/Basic")]
public class AttackPatternSO : ScriptableObject
{
    [Header("Основное")]
    public int range = 1;
    //public int damage = 10;

    [Header("Направления атаки")]
    public bool allowDiagonal = true;
    public bool allowStraight = false;

    [Header("Доп. поведение")]
    public bool canPierceThroughEnemies = false;

    public virtual List<GameObject> GetAttackableTiles(Vector2Int pos, TileComponent[,] board, int team, bool includeSelf = false)
    {
        List<GameObject> result = new();

        Vector2Int[] straightDirs = {
            Vector2Int.up, Vector2Int.down,
            Vector2Int.left, Vector2Int.right
        };

        Vector2Int[] diagonalDirs = {
            new Vector2Int(1, 1), new Vector2Int(-1, 1),
            new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        // если нужно — добавить центральную клетку
        if (includeSelf && IsInsideBoard(pos, board))
        {
            var centerTile = board[pos.x, pos.y];
            if (centerTile != null)
                result.Add(centerTile.gameObject);
        }

        void CheckDirs(Vector2Int[] dirs)
        {
            foreach (var dir in dirs)
            {
                Vector2Int current = pos;

                for (int i = 1; i <= range; i++)
                {
                    current += dir;

                    if (!IsInsideBoard(current, board)) break;

                    var tile = board[current.x, current.y];
                    result.Add(tile.gameObject);

                    if (!canPierceThroughEnemies && tile.currentPiece != null)
                        break;
                }
            }
        }

        if (allowStraight) CheckDirs(straightDirs);
        if (allowDiagonal) CheckDirs(diagonalDirs);

        return result;
    }

    private bool IsInsideBoard(Vector2Int pos, TileComponent[,] board)
    {
        return pos.x >= 0 && pos.x < board.GetLength(0) &&
               pos.y >= 0 && pos.y < board.GetLength(1);
    }
}