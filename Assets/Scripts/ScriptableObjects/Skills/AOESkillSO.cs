using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Skills/Skill/AOE Skill")]
public class AOESkillSO : SkillSO
{
    [Header("Область действия")]
    public int straightRadius = 1;
    public int diagonalRadius = 1;
    public bool affectStraight = true;
    public bool affectDiagonal = true;

    [SerializeField] private bool waveDamage = false;
    [SerializeField] private float waveDelay = 0.2f; // задержка между «кольцами» урона

    public override List<TileComponent> GetAffectedTiles(Vector2Int targetPos, TileComponent[,] board, PieceComponent user)
    {
        List<TileComponent> affectedTiles = new();

        Vector2Int[] straightDirs = {
            Vector2Int.up, Vector2Int.down,
            Vector2Int.left, Vector2Int.right
        };

        Vector2Int[] diagonalDirs = {
            new(1, 1), new(-1, 1),
            new(1, -1), new(-1, -1)
        };

        if (IsInsideBoard(targetPos, board))
        {
            var tile = board[targetPos.x, targetPos.y];
            if (tile.currentPiece == user && !canTargetSelf)
            {
                // Если это сам кастер и включено ограничение — пропускаем
            }
            else
            {
                affectedTiles.Add(tile);
            }
        }

        void AddTiles(Vector2Int[] dirs, int radius)
        {
            foreach (var dir in dirs)
            {
                for (int i = 1; i <= radius; i++)
                {
                    Vector2Int checkPos = targetPos + dir * i;
                    if (!IsInsideBoard(checkPos, board)) break;

                    affectedTiles.Add(board[checkPos.x, checkPos.y]);
                }
            }
        }

        if (affectStraight) AddTiles(straightDirs, straightRadius);
        if (affectDiagonal) AddTiles(diagonalDirs, diagonalRadius);

        return affectedTiles;
    }

    private bool IsInsideBoard(Vector2Int pos, TileComponent[,] board)
    {
        return pos.x >= 0 && pos.x < board.GetLength(0) &&
               pos.y >= 0 && pos.y < board.GetLength(1);
    }

    public override void Execute(Vector2Int targetPos, TileComponent[,] board, PieceComponent user)
    {
        var allTiles = GetAffectedTiles(targetPos, board, user);

        if (waveDamage)
        {
            user.StartCoroutine(DoWaveDamage(allTiles, user, targetPos));
        }
        else
        {
            // стандартная логика из SkillSO
            foreach (var tile in allTiles)
            {
                foreach (var effect in effects)
                {
                    effect.Apply(tile, user, this);
                }
            }
        }
    }

    private IEnumerator DoWaveDamage(List<TileComponent> tiles, PieceComponent user, Vector2Int targetPos)
    {
        PieceMover_NewInput.Instance?.LockInput(); // блокируем ввод

        Dictionary<int, List<TileComponent>> layers = new();

        foreach (var tile in tiles)
        {
            int dist = Mathf.Abs(tile.boardPosition.x - targetPos.x) +
                       Mathf.Abs(tile.boardPosition.y - targetPos.y); // Манхэттен
            if (!layers.ContainsKey(dist)) layers[dist] = new List<TileComponent>();
            layers[dist].Add(tile);
        }

        int maxLayer = 0;
        foreach (var kv in layers)
            maxLayer = Mathf.Max(maxLayer, kv.Key);

        for (int i = 0; i <= maxLayer; i++)
        {
            if (layers.ContainsKey(i))
            {
                foreach (var tile in layers[i])
                {
                    foreach (var effect in effects)
                    {
                        effect.Apply(tile, user, this);
                    }
                }
            }
            yield return new WaitForSeconds(waveDelay);
        }

        PieceMover_NewInput.Instance?.UnlockInput(); // разблокируем
    }
}