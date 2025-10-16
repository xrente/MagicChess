using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "NewMovementPattern", menuName = "Patterns/Movement/Basic")]
public class MovementPatternSO : ScriptableObject
{
    [Header("Типы движения")]
    public bool allowDiagonal = false;
    public bool allowStraight = true;

    [Header("Настройки")]
    public int range = 1;
    public bool stopOnCollision = true;

    [Header("Ограничения по направлению")]
    public bool forwardOnly = false;

    public virtual List<GameObject> GetAvailableTiles(Vector2Int pos, TileComponent[,] board, PieceComponent piece)
    {
        List<GameObject> result = new();
        if (piece == null) return result;

        int team = piece.team;
        Vector2Int forward = team == 0 ? Vector2Int.up : Vector2Int.down;

        // Пешка: первый ход — 2 клетки вперёд
        if (forwardOnly && range == 1 && !piece.hasMoved)
        {
            for (int i = 1; i <= 2; i++)
            {
                Vector2Int stepPos = pos + forward * i;
                if (!IsInsideBoard(stepPos, board)) break;

                var tile = board[stepPos.x, stepPos.y];
                if (tile.currentPiece == null)
                    result.Add(tile.gameObject);
                else
                    break;
            }

            return result;
        }

        Vector2Int[] straightDirs = {
            Vector2Int.up, Vector2Int.down,
            Vector2Int.left, Vector2Int.right
        };

        Vector2Int[] diagonalDirs = {
            new(1, 1), new(-1, 1),
            new(1, -1), new(-1, -1)
        };

        void CheckDirs(Vector2Int[] dirs)
        {
            foreach (var dir in dirs)
            {
                if (forwardOnly)
                {
                    bool isForward = (team == 0 && dir.y > 0) || (team == 1 && dir.y < 0);
                    if (!isForward) continue;
                }

                Vector2Int current = pos;

                for (int i = 1; i <= range; i++)
                {
                    current += dir;
                    if (!IsInsideBoard(current, board)) break;

                    var tile = board[current.x, current.y];
                    if (tile.currentPiece == null)
                    {
                        result.Add(tile.gameObject);
                    }
                    else
                    {
                        if (stopOnCollision) break;
                    }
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