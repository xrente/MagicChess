// MoveHistory.cs
using System.Collections.Generic;
using UnityEngine;

public class MoveHistory
{
    private Dictionary<int, List<Vector2Int>> piecePositionHistory = new Dictionary<int, List<Vector2Int>>();
    private Dictionary<int, int> moveCountThisTurn = new Dictionary<int, int>();

    public void RecordMove(int pieceId, Vector2Int from, Vector2Int to)
    {
        if (!piecePositionHistory.ContainsKey(pieceId))
        {
            piecePositionHistory[pieceId] = new List<Vector2Int>();
        }

        // Добавляем новую позицию
        piecePositionHistory[pieceId].Add(to);

        // Ограничиваем историю
        if (piecePositionHistory[pieceId].Count > 3)
            piecePositionHistory[pieceId].RemoveAt(0);

        // Считаем ходы в этом ходу
        if (!moveCountThisTurn.ContainsKey(pieceId))
            moveCountThisTurn[pieceId] = 0;
        moveCountThisTurn[pieceId]++;
    }

    public void ResetForNewTurn()
    {
        moveCountThisTurn.Clear();
    }

    /// <summary>
    /// Получить штраф за бесполезное движение
    /// </summary>
    public float GetUselessMovePenalty(int pieceId, Vector2Int targetPos)
    {
        float penalty = 0f;

        // Штраф за возврат на предыдущую позицию
        if (piecePositionHistory.ContainsKey(pieceId))
        {
            var history = piecePositionHistory[pieceId];

            // Штраф за возврат на только что покинутую клетку
            if (history.Count >= 1 && history[history.Count - 1] == targetPos)
                penalty -= 40f;

            // Штраф за циклическое движение (A->B->A)
            if (history.Count >= 2 && history[history.Count - 2] == targetPos)
                penalty -= 25f;
        }

        // Штраф за слишком много ходов одной фигурой за ход
        if (moveCountThisTurn.ContainsKey(pieceId) && moveCountThisTurn[pieceId] > 1)
        {
            penalty -= moveCountThisTurn[pieceId] * 15f;
        }

        return penalty;
    }

    /// <summary>
    /// Проверить, была ли фигура на этой позиции недавно
    /// </summary>
    public bool WasRecentlyAtPosition(int pieceId, Vector2Int position)
    {
        if (!piecePositionHistory.ContainsKey(pieceId))
            return false;

        return piecePositionHistory[pieceId].Contains(position);
    }
}