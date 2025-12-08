// MoveHistory.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Хранит историю перемещений фигур и выдаёт штрафы за бесполезные/циклические движения.
/// Метод GetUselessMovePenalty возвращает значение <= 0, которое следует прибавить к оценке хода (score += penalty).
/// </summary>
public class MoveHistory
{
    // --- Параметры для тонкой настройки ---
    public float UndoReturnPenalty = 200f;      // штраф за прямой возврат (A->B->A назад)
    public float CyclePenalty = 125f;           // штраф за циклическое движение (A->B->C->A и т.п.)
    public float MultiMovePenaltyPerExtra = 50f; // штраф за каждое дополнительное действие одной фигуры в рамках хода
    public int HistoryDepth = 2;                // сколько последних позиций хранить для каждой фигуры
    public int RecentMoveLookback = 2;          // сколько последних ходов анализировать для повторов
    public int EndgamePieceThreshold = 6;       // если на доске <= threshold фигур — усилить штрафы
    public float EndgameMultiplier = 2.5f;      // умножитель штрафов в эндшпеле

    // Основные структуры
    private Dictionary<int, List<Vector2Int>> piecePositionHistory = new Dictionary<int, List<Vector2Int>>();
    private Dictionary<int, int> moveCountThisTurn = new Dictionary<int, int>();

    // Доп. глобальная короткая история ходов (для обнаружения пинг-понга/повторов)
    private List<(int pieceId, Vector2Int from, Vector2Int to)> recentMoves = new List<(int, Vector2Int, Vector2Int)>();
    private int recentMovesMax = 32;

    public void RecordMove(int pieceId, Vector2Int from, Vector2Int to)
    {
        if (!piecePositionHistory.ContainsKey(pieceId))
        {
            piecePositionHistory[pieceId] = new List<Vector2Int>();
        }

        // Добавляем новую позицию
        piecePositionHistory[pieceId].Add(to);

        // Ограничиваем историю
        if (piecePositionHistory[pieceId].Count > HistoryDepth)
            piecePositionHistory[pieceId].RemoveAt(0);

        // Считаем ходы в этом ходе
        if (!moveCountThisTurn.ContainsKey(pieceId))
            moveCountThisTurn[pieceId] = 0;
        moveCountThisTurn[pieceId]++;

        // Добавляем в глобальную историю недавних ходов
        recentMoves.Add((pieceId, from, to));
        if (recentMoves.Count > recentMovesMax)
            recentMoves.RemoveAt(0);
    }

    /// <summary>
    /// Сбрасывает счётчики ходов для новой команды/хода.
    /// Вызывать в начале нового хода (ResetForNewTurn).
    /// </summary>
    public void ResetForNewTurn()
    {
        moveCountThisTurn.Clear();
        // Не стираем полную позиционную историю: это полезно для detection повторов через несколько ходов.
    }

    /// <summary>
    /// Получить штраф за бесполезное движение.
    /// Возвращает значение <= 0; прибавляйте его к score (score += penalty).
    /// Параметры:
    /// - pieceId - уникальный идентификатор фигуры (можно использовать instanceID или собственный id).
    /// - targetPos - клетка назначения.
    /// - isCapture - true, если ход является взятием (тогда штраф не применяется).
    /// - isAttack - true, если это атака (также не штрафуем в большинстве случаев).
    /// - totalAlivePieces - суммарное количество живых фигур на доске (нужно для эндшпель-модификатора).
    /// </summary>
    public float GetUselessMovePenalty(int pieceId, Vector2Int targetPos, bool isCapture = false, bool isAttack = false, int totalAlivePieces = 999)
    {
        // Если это захват или атака — обычно не считаем это "бесполезным"
        if (isCapture || isAttack)
            return 0f;

        float penalty = 0f;
        bool isEndgame = totalAlivePieces <= EndgamePieceThreshold;

        // Получаем историю конкретной фигуры
        if (piecePositionHistory.ContainsKey(pieceId))
        {
            var history = piecePositionHistory[pieceId];

            // 1) Прямой возврат на последнюю позицию (A -> B -> A) — сильный штраф
            if (history.Count >= 1 && history[history.Count - 1] == targetPos)
            {
                penalty -= UndoReturnPenalty;
            }

            // 2) Короткий цикл (например, была позиция 2 шага назад) — медиум штраф
            if (history.Count >= 2 && history[history.Count - 2] == targetPos)
            {
                penalty -= CyclePenalty;
            }

            // 3) Если фигура уже делала ходы в этом ходу — штраф за множественные перемещения
            if (moveCountThisTurn.ContainsKey(pieceId) && moveCountThisTurn[pieceId] > 0)
            {
                int extra = moveCountThisTurn[pieceId]; // 1 означает 1-е движение, 2 — второе
                // Штраф только за дополнительные ходы (т.е. если уже было 1 движение, extra-1)
                int extras = Mathf.Max(0, extra - 1);
                penalty -= extras * MultiMovePenaltyPerExtra;
            }
        }

        // 4) Глобальный детектор "пинг-понга": если в recentMoves есть обратный ход последнего хода (A->B) -> (B->A)
        if (recentMoves.Count >= 1)
        {
            var last = recentMoves[recentMoves.Count - 1];
            // last.to == move.from && last.from == move.to  => direct undo of last move by other piece
            if (last.to == targetPos)
            {
                // Если последняя запись была от другой фигуры, и сейчас мы возвращаемся — небольшой штраф (умножаем на 0.5)
                if (last.pieceId != pieceId)
                    penalty -= UndoReturnPenalty * 0.5f;
            }

            // проверить короткие повторные шаблоны: подсчитать, сколько раз точно такой же (from->to) уже случался в lookback
            int repeats = 0;
            int lookback = RecentMoveLookback;
            for (int i = recentMoves.Count - 1; i >= 0 && i >= recentMoves.Count - lookback; --i)
            {
                var r = recentMoves[i];
                if (r.pieceId == pieceId && r.to == targetPos) repeats++;
            }
            if (repeats > 0)
            {
                // умножаем штраф за повторы (меньше, чем основый undo)
                penalty -= repeats * (CyclePenalty * 0.6f);
            }
        }

        // 5) В эндшпеле усиливаем штрафы (чтобы в концовке не болтались туда-сюда)
        if (isEndgame && penalty < 0f)
        {
            penalty *= EndgameMultiplier;
        }

        return penalty;
    }

    /// <summary>
    /// Был ли кусок недавно на позиции (чтобы дополнительно исключить бесполезные перемещения).
    /// </summary>
    public bool WasRecentlyAtPosition(int pieceId, Vector2Int position)
    {
        if (!piecePositionHistory.ContainsKey(pieceId))
            return false;
        return piecePositionHistory[pieceId].Contains(position);
    }

    /// <summary>
    /// Очистить всю историю (например, при рестарте партии).
    /// </summary>
    public void ClearAllHistory()
    {
        piecePositionHistory.Clear();
        moveCountThisTurn.Clear();
        recentMoves.Clear();
    }
}
