using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Patterns/Movement/Knight")]
public class KnightMovementPatternSO : MovementPatternSO
{
    public override List<GameObject> GetAvailableTiles(Vector2Int pos, TileComponent[,] board, PieceComponent piece)
    {
        List<GameObject> result = new();
        Vector2Int[] knightMoves = new Vector2Int[]
        {
            new(2, 1), new(1, 2), new(-1, 2), new(-2, 1),
            new(-2, -1), new(-1, -2), new(1, -2), new(2, -1)
        };

        foreach (Vector2Int offset in knightMoves)
        {
            Vector2Int target = pos + offset;
            if (IsInsideBoard(target, board))
            {
                var tile = board[target.x, target.y];

                // Добавляем только если пусто или стоит враг
                if (tile.currentPiece == null)
                {
                    result.Add(tile.gameObject);
                }
                else
                {
                    PieceComponent other = tile.currentPiece.GetComponent<PieceComponent>();
                    if (other != null && other.team != piece.team)
                    {
                        result.Add(tile.gameObject);
                    }
                }
            }
        }

        return result;
    }

    private bool IsInsideBoard(Vector2Int pos, TileComponent[,] board)
    {
        return pos.x >= 0 && pos.x < board.GetLength(0) &&
               pos.y >= 0 && pos.y < board.GetLength(1);
    }
}