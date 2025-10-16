using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Skills/Ultimate/Linear AOE Ultimate Skill")]
public class LinearAOEUltimateSkillSO : SkillSO, IUltimateSkillInfo
{
    [Header("Заряд ульты")]
    public int maxCharge = 100;
    public int chargePerHit = 5;
    public int chargePerBeingHit = 2;
    public int chargePerTurn = 25;

    [Header("Мана")]
    public bool requiresMana = true;

    [Header("Линейная область действия")]
    [Min(1)] public int length = 3;               // Длина для прямых направлений
    [Min(1)] public int diagonalLength = 2;       // Отдельная длина для диагоналей
    public bool allowDiagonal = false;            // Разрешить 8 направлений (иначе только 4)

    [Header("Столкновения")]
    public bool stopOnBlocker = false;            // Остановить луч на первом блокере
    public bool includeBlockerTile = true;        // Включать ли клетку с блокером в поражение

    [Header("Wave (постепенно по клеткам)")]
    public bool waveDamage = false;
    [Min(0f)] public float waveDelay = 0.15f;

    // Возвращаем список TileComponent, которые будут поражены при клике по targetPos
    public override List<TileComponent> GetAffectedTiles(Vector2Int targetPos, TileComponent[,] board, PieceComponent user)
    {
        var tiles = new List<TileComponent>();
        Vector2Int start = user.boardPosition;
        Vector2Int delta = targetPos - start;

        // Определяем направление шага по сетке
        Vector2Int dir;
        bool isDiagonal = false;

        if (allowDiagonal)
        {
            dir = new Vector2Int(
                Mathf.Clamp(delta.x, -1, 1),
                Mathf.Clamp(delta.y, -1, 1)
            );
            if (dir == Vector2Int.zero) return tiles; // клик по себе / нет направления
            isDiagonal = (Mathf.Abs(dir.x) == 1 && Mathf.Abs(dir.y) == 1);
        }
        else
        {
            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                dir = new Vector2Int(Mathf.Clamp(delta.x, -1, 1), 0);
            else
                dir = new Vector2Int(0, Mathf.Clamp(delta.y, -1, 1));

            if (dir == Vector2Int.zero) return tiles;
            isDiagonal = false;
        }

        // Выбираем длину в зависимости от того, диагональное ли направление
        int effectiveLength = isDiagonal ? diagonalLength : length;
        if (effectiveLength < 1) effectiveLength = 1;

        int maxX = board.GetLength(0);
        int maxY = board.GetLength(1);

        Vector2Int pos = start;
        for (int i = 1; i <= effectiveLength; i++)
        {
            pos += dir;
            if (pos.x < 0 || pos.x >= maxX || pos.y < 0 || pos.y >= maxY)
                break;

            var tile = board[pos.x, pos.y];

            // Учитываем canTargetSelf только для центра: здесь центр — это start+dir*i, поэтому кастер не попадёт в линейку, кроме случая i==0 (мы начинаем с 1)
            tiles.Add(tile);

            if (stopOnBlocker && tile.currentPiece != null)
            {
                if (!includeBlockerTile)
                    tiles.RemoveAt(tiles.Count - 1);
                break;
            }
        }

        return tiles;
    }

    // Выполнение ульты (волна или мгновенно)
    public override void Execute(Vector2Int targetPos, TileComponent[,] board, PieceComponent user)
    {
        var allTiles = GetAffectedTiles(targetPos, board, user);

        if (waveDamage)
        {
            user.StartCoroutine(DoWaveDamage(allTiles, user));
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

        // Примечание: здесь НЕ снимаем заряд/ману — вызов Execute обычно делается из внешней логики (SkillHandler / PieceComponent),
        // где после успешного применения нужно списать заряд ульты и ману:
        // например: user.Ultimates?.ResetCharge(); if (requiresMana) user.Stats.SpendMana(manaCost);
        // Подстраивай это под твою реализацию UltimateHandler.
    }

    private IEnumerator DoWaveDamage(List<TileComponent> tiles, PieceComponent user)
    {
        PieceMover_NewInput.Instance?.LockInput(); // блокируем ввод

        for (int i = 0; i < tiles.Count; i++)
        {
            var tile = tiles[i];
            foreach (var effect in effects)
            {
                effect.Apply(tile, user, this);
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