// SimpleStrategicGoals.cs
using System.Collections.Generic;
using UnityEngine;

public class SimpleStrategicGoals
{
    public enum GoalPriority
    {
        VeryHigh, // Защита короля, мат
        High,     // Атака на короля, выигрыш материала
        Medium,   // Контроль центра, развитие
        Low       // Пешечная структура, мелочи
    }

    public GoalPriority EvaluatePositionPriority(GameState state, int team)
    {
        // 1. Проверяем мат
        if (MoveGenerator.IsCheckmate(state, team))
            return GoalPriority.VeryHigh;

        // 2. Проверяем шах
        if (MoveGenerator.IsKingInCheck(state, team))
            return GoalPriority.VeryHigh;

        // 3. Проверяем возможность атаки на вражеского короля
        if (CanAttackEnemyKing(state, team))
            return GoalPriority.High;

        // 4. Проверяем материальный перевес
        float materialBalance = CalculateMaterialBalance(state, team);
        if (materialBalance < -500f) // Проигрываем в материале
            return GoalPriority.High;

        return GoalPriority.Medium;
    }

    /// <summary>
    /// Получить рекомендации для текущей позиции
    /// </summary>
    public List<string> GetPositionRecommendations(GameState state, int team)
    {
        var recommendations = new List<string>();

        if (MoveGenerator.IsKingInCheck(state, team))
            recommendations.Add("Король под шахом! Защищайтесь!");

        if (CanAttackEnemyKing(state, team))
            recommendations.Add("Атакуйте вражеского короля!");

        if (IsMaterialAhead(state, team))
            recommendations.Add("У вас материальный перевес - упрощайте позицию");
        else if (IsMaterialBehind(state, team))
            recommendations.Add("Вы проигрываете в материале - ищите тактические возможности");

        if (!IsCenterControlled(state, team))
            recommendations.Add("Захватите центр доски");

        if (CountUndevelopedPieces(state, team) > 2)
            recommendations.Add("Развивайте фигуры");

        return recommendations;
    }

    private bool CanAttackEnemyKing(GameState state, int team)
    {
        var enemyKing = FindKing(state, 1 - team);
        if (enemyKing == null) return false;

        foreach (var piece in state.GetPiecesForTeam(team))
        {
            var attackPositions = MoveGenerator.GenerateAttackPositions(state, piece);
            if (attackPositions.Contains(enemyKing.Position))
                return true;
        }

        return false;
    }

    private float CalculateMaterialBalance(GameState state, int team)
    {
        float myMaterial = 0f;
        float enemyMaterial = 0f;

        foreach (var piece in state.AllPieces)
        {
            float value = GetPieceValue(piece);
            if (piece.Team == team)
                myMaterial += value;
            else
                enemyMaterial += value;
        }

        return myMaterial - enemyMaterial;
    }

    private bool IsMaterialAhead(GameState state, int team)
    {
        return CalculateMaterialBalance(state, team) > 100f;
    }

    private bool IsMaterialBehind(GameState state, int team)
    {
        return CalculateMaterialBalance(state, team) < -100f;
    }

    private bool IsCenterControlled(GameState state, int team)
    {
        Vector2Int[] centerSquares = {
            new(3, 3), new(3, 4), new(4, 3), new(4, 4)
        };

        int centerControl = 0;
        foreach (var square in centerSquares)
        {
            if (IsSquareAttackedBy(state, square, team))
                centerControl++;
        }

        return centerControl >= 3; // Контролируем минимум 3 из 4 центральных клеток
    }

    private int CountUndevelopedPieces(GameState state, int team)
    {
        int undeveloped = 0;

        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (piece.Type == PieceType.Pawn) continue;

            // Проверяем, вышла ли фигура со своей половины
            bool isDeveloped = (team == 0 && piece.Position.y > 1) ||
                              (team == 1 && piece.Position.y < 6);

            if (!isDeveloped)
                undeveloped++;
        }

        return undeveloped;
    }

    private PieceState FindKing(GameState state, int team)
    {
        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (piece.Type == PieceType.King)
                return piece;
        }
        return null;
    }

    private bool IsSquareAttackedBy(GameState state, Vector2Int square, int team)
    {
        foreach (var piece in state.GetPiecesForTeam(team))
        {
            var attackPositions = MoveGenerator.GenerateAttackPositions(state, piece);
            if (attackPositions.Contains(square))
                return true;
        }
        return false;
    }

    private float GetPieceValue(PieceState piece)
    {
        return piece.Type switch
        {
            PieceType.King => 10000f,
            PieceType.Queen => 900f,
            PieceType.Rook => 500f,
            PieceType.Bishop => 330f,
            PieceType.Knight => 320f,
            PieceType.Pawn => 100f,
            _ => 100f
        };
    }
}