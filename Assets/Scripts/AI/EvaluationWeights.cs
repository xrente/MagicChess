using UnityEngine;

/// <summary>
/// Настраиваемые веса для оценочной функции
/// </summary>
[CreateAssetMenu(fileName = "NewEvaluationWeights", menuName = "AI/Evaluation Weights")]
public class EvaluationWeights : ScriptableObject
{
    [Header("1. Material Weights (Материальные веса)")]
    [Tooltip("Ценность короля")]
    public float KingWeight = 10000f;

    [Tooltip("Ценность ферзя")]
    public float QueenWeight = 900f;

    [Tooltip("Ценность ладьи")]
    public float RookWeight = 500f;

    [Tooltip("Ценность слона")]
    public float BishopWeight = 330f;

    [Tooltip("Ценность коня")]
    public float KnightWeight = 320f;

    [Tooltip("Ценность пешки")]
    public float PawnWeight = 100f;

    [Header("2. Positional Weights (Позиционные веса)")]
    [Tooltip("Контроль центральных клеток")]
    public float CenterControl = 0.5f;

    [Tooltip("Развитие фигур (выход с начальных позиций)")]
    public float PieceDevelopment = 0.3f;

    [Tooltip("Безопасность короля")]
    public float KingSafety = 2.0f;

    [Tooltip("Структура пешек")]
    public float PawnStructure = 0.2f;

    [Header("3. Mobility Weights (Мобильность)")]
    [Tooltip("Величина за каждый возможный ход")]
    public float Mobility = 0.1f;

    [Tooltip("Бонус за атаку на вражеские фигуры")]
    public float AttackPressure = 0.2f;

    [Tooltip("Бонус за защиту своих фигур")]
    public float DefenseCoverage = 0.15f;

    [Header("4. Health & Resource Weights (Здоровье и ресурсы)")]
    [Tooltip("Вес за каждую единицу здоровья")]
    public float HealthWeight = 0.1f;

    [Tooltip("Преимущество в стамине")]
    public float StaminaAdvantage = 0.05f;

    [Header("5. Advanced Tactical (Тактические факторы)")]
    [Tooltip("Штраф за висячие фигуры")]
    public float HangingPiecePenalty = -0.5f;

    [Tooltip("Бонус за сдвоенные фигуры")]
    public float PieceCoordination = 0.1f;

    [Tooltip("Бонус за угрозу мата")]
    public float MateThreat = 5.0f;

    [Header("6. Game Phase Adjustments (Коррекция по фазе игры)")]
    [Tooltip("Влияние фазы игры на оценку")]
    public float GamePhaseInfluence = 0.5f;

    /// <summary>
    /// Копировать веса
    /// </summary>
    public EvaluationWeights Clone()
    {
        return new EvaluationWeights
        {
            // Material
            KingWeight = this.KingWeight,
            QueenWeight = this.QueenWeight,
            RookWeight = this.RookWeight,
            BishopWeight = this.BishopWeight,
            KnightWeight = this.KnightWeight,
            PawnWeight = this.PawnWeight,

            // Positional
            CenterControl = this.CenterControl,
            PieceDevelopment = this.PieceDevelopment,
            KingSafety = this.KingSafety,
            PawnStructure = this.PawnStructure,

            // Mobility
            Mobility = this.Mobility,
            AttackPressure = this.AttackPressure,
            DefenseCoverage = this.DefenseCoverage,

            // Health & Resources
            HealthWeight = this.HealthWeight,
            StaminaAdvantage = this.StaminaAdvantage,

            // Advanced
            HangingPiecePenalty = this.HangingPiecePenalty,
            PieceCoordination = this.PieceCoordination,
            MateThreat = this.MateThreat,

            // Game Phase
            GamePhaseInfluence = this.GamePhaseInfluence
        };
    }

    /// <summary>
    /// Создать агрессивный набор весов
    /// </summary>
    public static EvaluationWeights CreateAggressive()
    {
        return new EvaluationWeights
        {
            KingWeight = 10000f,
            QueenWeight = 950f,
            RookWeight = 520f,
            BishopWeight = 340f,
            KnightWeight = 330f,
            PawnWeight = 110f,

            CenterControl = 0.7f,
            PieceDevelopment = 0.4f,
            KingSafety = 1.5f, // Меньше внимания безопасности
            PawnStructure = 0.1f,

            Mobility = 0.15f,
            AttackPressure = 0.3f, // Больше давления
            DefenseCoverage = 0.1f, // Меньше защиты

            HealthWeight = 0.08f,
            StaminaAdvantage = 0.04f,

            HangingPiecePenalty = -0.3f, // Меньший штраф
            PieceCoordination = 0.15f,
            MateThreat = 6.0f,

            GamePhaseInfluence = 0.6f
        };
    }

    /// <summary>
    /// Создать защитный набор весов
    /// </summary>
    public static EvaluationWeights CreateDefensive()
    {
        return new EvaluationWeights
        {
            KingWeight = 10000f,
            QueenWeight = 850f,
            RookWeight = 480f,
            BishopWeight = 320f,
            KnightWeight = 310f,
            PawnWeight = 90f,

            CenterControl = 0.3f,
            PieceDevelopment = 0.2f,
            KingSafety = 3.0f, // Больше внимания безопасности
            PawnStructure = 0.3f,

            Mobility = 0.05f,
            AttackPressure = 0.1f, // Меньше давления
            DefenseCoverage = 0.25f, // Больше защиты

            HealthWeight = 0.12f,
            StaminaAdvantage = 0.06f,

            HangingPiecePenalty = -0.7f, // Больший штраф
            PieceCoordination = 0.05f,
            MateThreat = 4.0f,

            GamePhaseInfluence = 0.4f
        };
    }

    /// <summary>
    /// Создать сбалансированный набор весов
    /// </summary>
    public static EvaluationWeights CreateBalanced()
    {
        return new EvaluationWeights(); // Использует значения по умолчанию
    }
}