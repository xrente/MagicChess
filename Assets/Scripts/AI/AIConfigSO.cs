// AIConfigSO.cs - обновленная версия
using UnityEngine;

[CreateAssetMenu(fileName = "NewAIConfig", menuName = "AI/AI Configuration")]
public class AIConfigSO : ScriptableObject
{
    [Header("Basic Settings")]
    public AIManager.AIStrategy strategy = AIManager.AIStrategy.Minimax;
    public float actionDelay = 0.35f;

    [Header("Minimax Settings")]
    public EvaluationWeights evaluationWeights;
    public int searchDepth = 3;
    public float timeLimitMs = 2000f;
    public bool useIterativeDeepening = true;
    public bool useTranspositionTable = true;
    public bool enableSkillUsage = false;

    [Header("Planning Settings")]
    [Range(1, 4)] public int planningDepth = 2;
    [Range(1, 6)] public int maxActionsPerTurn = 4;

    [Header("Fallback Settings")]
    public bool fallbackToSimple = true;

    /// <summary>
    /// Применить конфигурацию к AIManager
    /// </summary>
    public void ApplyTo(AIManager manager)
    {
        if (manager == null) return;

        // Включаем использование конфига
        manager.useConfigSO = true;
        manager.aiConfig = this;

        // Принудительно пересчитываем настройки
        manager.SendMessage("CalculateActiveSettings", SendMessageOptions.DontRequireReceiver);
        manager.SendMessage("InitializeAI", SendMessageOptions.DontRequireReceiver);
    }
}