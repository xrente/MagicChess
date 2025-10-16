using System.Collections.Generic;
using UnityEngine;

public class MovementPattern : MonoBehaviour, IPieceMovement
{
    public MovementPatternSO pattern;

    public List<GameObject> GetAvailableTiles(Vector2Int pos, TileComponent[,] board)
    {
        List<GameObject> result = new();
        PieceComponent piece = GetComponent<PieceComponent>();
        int team = piece != null ? piece.team : 0;

        Vector2Int forward = team == 0 ? Vector2Int.up : Vector2Int.down;

        // Пешка: особый случай — первый двойной ход
        if (pattern.forwardOnly && pattern.range == 1 && piece != null && !piece.hasMoved)
        {
            for (int i = 1; i <= 2; i++)
            {
                Vector2Int stepPos = pos + forward * i;
                if (!IsInsideBoard(stepPos, board)) break;

                var tile = board[stepPos.x, stepPos.y];
                if (tile.currentPiece == null)
                    result.Add(tile.gameObject);
                else
                    break; // нельзя перепрыгивать
            }

            return result; // не проверяем обычные ходы — первый раз только вперёд
        }

        // 🟢 Обычное поведение
        Vector2Int[] straightDirs = {
        Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right
    };

        Vector2Int[] diagonalDirs = {
        new(1, 1), new(-1, 1), new(1, -1), new(-1, -1)
    };

        void CheckDirs(Vector2Int[] dirs)
        {
            foreach (var dir in dirs)
            {
                if (pattern.forwardOnly)
                {
                    bool isForward = (team == 0 && dir.y > 0) || (team == 1 && dir.y < 0);
                    if (!isForward) continue;
                }

                Vector2Int current = pos;

                for (int i = 1; i <= pattern.range; i++)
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
                        if (pattern.stopOnCollision)
                            break;
                    }
                }
            }
        }

        if (pattern.allowStraight) CheckDirs(straightDirs);
        if (pattern.allowDiagonal) CheckDirs(diagonalDirs);

        return result;
    }

    private bool IsInsideBoard(Vector2Int pos, TileComponent[,] board)
    {
        return pos.x >= 0 && pos.x < board.GetLength(0) &&
               pos.y >= 0 && pos.y < board.GetLength(1);
    }
}
