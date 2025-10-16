using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Skills/Ultimate/AOE Ultimate Skill")]
public class AOEUltimateSkillSO : SkillSO, IUltimateSkillInfo
{
    [Header("Заряд ульты")]
    public int maxCharge = 100;
    public int chargePerHit = 5;
    public int chargePerBeingHit = 2;
    public int chargePerTurn = 25;

    [Header("Мана")]
    public bool requiresMana = true;

    [Header("Область действия")]
    public int straightRadius = 1;
    public int diagonalRadius = 1;
    public bool affectStraight = true;
    public bool affectDiagonal = true;

    [Header("Wave damage")]
    public bool waveDamage = false;
    public float waveDelay = 0.15f;

    public override List<TileComponent> GetAffectedTiles(Vector2Int targetPos, TileComponent[,] board, PieceComponent user)
    {
        List<TileComponent> affectedTiles = new();

        Vector2Int[] straightDirs = {
            Vector2Int.up, Vector2Int.down,
            Vector2Int.left, Vector2Int.right
        };

        Vector2Int[] diagonalDirs = {
            new Vector2Int(1, 1), new Vector2Int(-1, 1),
            new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        if (IsInsideBoard(targetPos, board))
        {
            var tile = board[targetPos.x, targetPos.y];
            if (tile.currentPiece == user && !canTargetSelf)
            {
                // игнорируем клетку кастера
            }
            else
            {
                affectedTiles.Add(tile);
            }
        }

        void AddTilesInDir(Vector2Int[] dirs, int radius)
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

        if (affectStraight) AddTilesInDir(straightDirs, straightRadius);
        if (affectDiagonal) AddTilesInDir(diagonalDirs, diagonalRadius);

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