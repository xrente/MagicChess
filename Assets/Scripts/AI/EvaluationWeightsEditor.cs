#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EvaluationWeights))]
public class EvaluationWeightsEditor : Editor
{
    public override void OnInspectorGUI()
    {
        // Отрисовка дефолтного инспектора
        DrawDefaultInspector();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Quick Presets", EditorStyles.boldLabel);

        GUILayout.BeginHorizontal();

        if (GUILayout.Button("Aggressive"))
        {
            ApplyPreset(EvaluationWeights.CreateAggressive());
        }

        if (GUILayout.Button("Defensive"))
        {
            ApplyPreset(EvaluationWeights.CreateDefensive());
        }

        if (GUILayout.Button("Balanced"))
        {
            ApplyPreset(EvaluationWeights.CreateBalanced());
        }

        GUILayout.EndHorizontal();

        EditorGUILayout.Space();

        if (GUILayout.Button("Reset to Defaults"))
        {
            ApplyPreset(new EvaluationWeights());
        }
    }

    private void ApplyPreset(EvaluationWeights preset)
    {
        var weights = (EvaluationWeights)target;

        // Копируем все поля вручную (без SerializedObject)
        weights.KingWeight = preset.KingWeight;
        weights.QueenWeight = preset.QueenWeight;
        weights.RookWeight = preset.RookWeight;
        weights.BishopWeight = preset.BishopWeight;
        weights.KnightWeight = preset.KnightWeight;
        weights.PawnWeight = preset.PawnWeight;

        weights.CenterControl = preset.CenterControl;
        weights.PieceDevelopment = preset.PieceDevelopment;
        weights.KingSafety = preset.KingSafety;
        weights.PawnStructure = preset.PawnStructure;

        weights.Mobility = preset.Mobility;
        weights.AttackPressure = preset.AttackPressure;
        weights.DefenseCoverage = preset.DefenseCoverage;

        weights.HealthWeight = preset.HealthWeight;
        weights.StaminaAdvantage = preset.StaminaAdvantage;

        weights.HangingPiecePenalty = preset.HangingPiecePenalty;
        weights.PieceCoordination = preset.PieceCoordination;
        weights.MateThreat = preset.MateThreat;

        weights.GamePhaseInfluence = preset.GamePhaseInfluence;

        // Помечаем как измененный
        EditorUtility.SetDirty(weights);

        Debug.Log($"Applied preset: {preset.name}");
    }
}
#endif