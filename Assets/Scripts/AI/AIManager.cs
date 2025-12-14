using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static UnityEditor.LightingExplorerTableColumn;

public class AIManager : MonoBehaviour
{
    [Header("AI Configuration")]
    [Tooltip("ID команды которую управляет ИИ (по умолчанию 1 = черные)")]
    public int aiTeam = 1;

    [Header("AI Strategy")]
    public AIStrategy strategy = AIStrategy.Minimax;

    [Header("Configuration Options")]
    [Tooltip("Использовать ScriptableObject конфиг (приоритет) или настройки ниже")]
    public bool useConfigSO = false;
    public AIConfigSO aiConfig;

    [Header("Minimax Settings (используются если useConfigSO = false)")]
    public EvaluationWeights minimaxWeights;
    public int minimaxDepth = 3;
    public float minimaxTimeLimit = 2000f;
    public bool useIterativeDeepening = true;
    public bool useTranspositionTable = true;
    public bool enableSkillUsage = false;

    [Header("Heuristic Settings (используются если useConfigSO = false)")]
    [Tooltip("Задержка между действиями отдельных юнитов (сек)")]
    public float actionDelay = 0.35f;

    [Header("AI Heuristic Weights (для Simple стратегии)")]
    [Space(10)]
    public int weightEnemies = 18;
    public int weightKills = 160;
    public int weightValue = 8;
    public int weightAlliesPenalty = 140;
    public int weightRetaliation = 28;
    public int weightLowHpPenalty = 220;
    public int weightUltimateBonus = 90;

    // Компоненты
    private AdvancedAI advancedAI;
    private bool busy = false;
    private bool subscribedToTurnManager = false;
    private Coroutine waitForTMCoroutine = null;

    // Активные настройки (рассчитанные из конфига или полей инспектора)
    private ActiveAISettings activeSettings;

    public enum AIStrategy
    {
        Simple,     // Простая эвристика (старый алгоритм)
        Minimax     // Minimax с альфа-бета отсечением
    }

    /// <summary>
    /// Активные настройки ИИ (рассчитанные на старте)
    /// </summary>
    private struct ActiveAISettings
    {
        public AIStrategy Strategy;
        public int Team;
        public float ActionDelay;

        // Minimax settings
        public EvaluationWeights EvaluationWeights;
        public int SearchDepth;
        public float TimeLimitMs;
        public bool UseIterativeDeepening;
        public bool UseTranspositionTable;
        public bool EnableSkillUsage;

        // Heuristic weights
        public int WeightEnemies;
        public int WeightKills;
        public int WeightValue;
        public int WeightAlliesPenalty;
        public int WeightRetaliation;
        public int WeightLowHpPenalty;
        public int WeightUltimateBonus;

        public static ActiveAISettings Default()
        {
            return new ActiveAISettings
            {
                Strategy = AIStrategy.Minimax,
                Team = 1,
                ActionDelay = 0.35f,
                EvaluationWeights = EvaluationWeights.CreateBalanced(),
                SearchDepth = 3,
                TimeLimitMs = 2000f,
                UseIterativeDeepening = true,
                UseTranspositionTable = true,
                EnableSkillUsage = false,
                WeightEnemies = 18,
                WeightKills = 160,
                WeightValue = 8,
                WeightAlliesPenalty = 140,
                WeightRetaliation = 28,
                WeightLowHpPenalty = 220,
                WeightUltimateBonus = 90
            };
        }
    }

    private void Awake()
    {
        CalculateActiveSettings();
        InitializeAI();
    }

    /// <summary>
    /// Рассчитать активные настройки на основе конфига или полей инспектора
    /// </summary>
    private void CalculateActiveSettings()
    {
        activeSettings = ActiveAISettings.Default();

        // Если используем конфиг SO, берем значения оттуда
        if (useConfigSO && aiConfig != null)
        {
            activeSettings.Strategy = aiConfig.strategy;
            activeSettings.Team = aiTeam; // Команду берем из поля инспектора
            activeSettings.ActionDelay = aiConfig.actionDelay;

            // Minimax settings
            activeSettings.EvaluationWeights = aiConfig.evaluationWeights;
            activeSettings.SearchDepth = aiConfig.searchDepth;
            activeSettings.TimeLimitMs = aiConfig.timeLimitMs;
            activeSettings.UseIterativeDeepening = aiConfig.useIterativeDeepening;
            activeSettings.UseTranspositionTable = aiConfig.useTranspositionTable;
            activeSettings.EnableSkillUsage = aiConfig.enableSkillUsage;

            // Heuristic weights оставляем по умолчанию (в конфиге их нет)
        }
        else
        {
            // Используем значения из полей инспектора
            activeSettings.Strategy = strategy;
            activeSettings.Team = aiTeam;
            activeSettings.ActionDelay = actionDelay;

            // Minimax settings
            activeSettings.EvaluationWeights = minimaxWeights;
            activeSettings.SearchDepth = minimaxDepth;
            activeSettings.TimeLimitMs = minimaxTimeLimit;
            activeSettings.UseIterativeDeepening = useIterativeDeepening;
            activeSettings.UseTranspositionTable = useTranspositionTable;
            activeSettings.EnableSkillUsage = enableSkillUsage;

            // Heuristic weights
            activeSettings.WeightEnemies = weightEnemies;
            activeSettings.WeightKills = weightKills;
            activeSettings.WeightValue = weightValue;
            activeSettings.WeightAlliesPenalty = weightAlliesPenalty;
            activeSettings.WeightRetaliation = weightRetaliation;
            activeSettings.WeightLowHpPenalty = weightLowHpPenalty;
            activeSettings.WeightUltimateBonus = weightUltimateBonus;
        }

        // Если веса не назначены, создаем сбалансированные
        if (activeSettings.EvaluationWeights == null)
        {
            activeSettings.EvaluationWeights = EvaluationWeights.CreateBalanced();
            Debug.LogWarning("EvaluationWeights not assigned, using balanced preset");
        }
    }
    /// <summary>
    /// Инициализировать AI компоненты
    /// </summary>
    private void InitializeAI()
    {
        // Инициализируем AdvancedAI если нужна Minimax стратегия
        if (activeSettings.Strategy == AIStrategy.Minimax)
        {
            advancedAI = gameObject.AddComponent<AdvancedAI>();
            advancedAI.aiTeam = activeSettings.Team;
            advancedAI.evaluationWeights = activeSettings.EvaluationWeights;
            advancedAI.searchDepth = activeSettings.SearchDepth;
            advancedAI.timeLimitMs = activeSettings.TimeLimitMs;
            advancedAI.useIterativeDeepening = activeSettings.UseIterativeDeepening;
            advancedAI.useTranspositionTable = activeSettings.UseTranspositionTable;
            advancedAI.enableSkillUsage = activeSettings.EnableSkillUsage;
            advancedAI.actionDelay = activeSettings.ActionDelay;
            // Сформируем короткую строку конфигурации
            string cfg = $"Minimax_d{activeSettings.SearchDepth}_tt{activeSettings.UseTranspositionTable}_id{activeSettings.UseIterativeDeepening}";

            Debug.Log($"AdvancedAI initialized for team {activeSettings.Team}, " +
                     $"depth {activeSettings.SearchDepth}, " +
                     $"time limit {activeSettings.TimeLimitMs}ms");
        }
        else
        {
            Debug.Log($"Simple AI initialized for team {activeSettings.Team}");
        }
    }

    private void OnEnable()
    {
        TrySubscribeToTurnManager();
    }

    private void OnDisable()
    {
        TryUnsubscribeFromTurnManager();
        if (waitForTMCoroutine != null)
        {
            StopCoroutine(waitForTMCoroutine);
            waitForTMCoroutine = null;
        }
    }

    private void Start()
    {
        TrySubscribeToTurnManager();
        StartCoroutine(DelayedGameStart());
    }

    private void TrySubscribeToTurnManager()
    {
        if (subscribedToTurnManager) return;

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnChanged.AddListener(OnTurnChanged);
            subscribedToTurnManager = true;
            Debug.Log($"AIManager subscribed to TurnManager for team {activeSettings.Team}");
        }
        else
        {
            if (waitForTMCoroutine == null)
                waitForTMCoroutine = StartCoroutine(WaitForTurnManagerAndSubscribe());
        }
    }

    private IEnumerator DelayedGameStart()
    {
        yield return new WaitForSeconds(0.5f);

        if (DataCollector.Instance != null)
        {
            DataCollector.Instance.ResetForNewGame();
            string whiteConfig = GetConfigString(0);
            string blackConfig = GetConfigString(1);
            int seed = Random.Range(int.MinValue, int.MaxValue);

            DataCollector.Instance.StartGame(whiteConfig, blackConfig, seed);
            Debug.Log($"Game recording started. White: {whiteConfig}, Black: {blackConfig}");
        }
    }

    private IEnumerator WaitForTurnManagerAndSubscribe()
    {
        float timeout = 5f;
        float t = 0f;
        while (TurnManager.Instance == null && t < timeout)
        {
            t += Time.deltaTime;
            yield return null;
        }

        waitForTMCoroutine = null;
        if (TurnManager.Instance != null && !subscribedToTurnManager)
        {
            TurnManager.Instance.OnTurnChanged.AddListener(OnTurnChanged);
            subscribedToTurnManager = true;
            Debug.Log($"AIManager subscribed (after wait) to TurnManager for team {activeSettings.Team}");
        }
    }

    private void TryUnsubscribeFromTurnManager()
    {
        if (!subscribedToTurnManager) return;
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnChanged.RemoveListener(OnTurnChanged);
        }
        subscribedToTurnManager = false;
    }

    private void OnTurnChanged(bool isWhiteTurn)
    {
        bool aiShouldMove = (TurnManager.Instance != null && TurnManager.Instance.currentTeam == activeSettings.Team);
        if (aiShouldMove && !busy)
        {
            StartCoroutine(RunAITurn());
        }
    }

    private IEnumerator RunAITurn()
    {
        LoggerManager.Instance?.LogInfo($"===== AI TURN START (Strategy: {activeSettings.Strategy}, Team: {activeSettings.Team}) =====");
        busy = true;

        // Выбираем стратегию
        switch (activeSettings.Strategy)
        {
            case AIStrategy.Simple:
                yield return RunSimpleAITurn();
                break;
            case AIStrategy.Minimax:
                yield return RunMinimaxAITurn();
                break;
        }

        LoggerManager.Instance?.LogInfo("===== AI TURN END =====");
        if (activeSettings.ActionDelay > 0f) yield return new WaitForSeconds(0.2f);

        // Проверяем, закончилась ли игра после этого хода
        //CheckAndEndGameIfFinished();

        // Завершаем ход
        TurnManager.Instance.EndTurn();
        busy = false;
    }

    private void CheckAndEndGameIfFinished()
    {
        // Проверяем через BoardManager или GameState
        var currentState = GameState.CaptureCurrentState();

        if (currentState.IsGameOver && currentState.WinningTeam.HasValue)
        {
            int winner = currentState.WinningTeam.Value;
            Debug.Log($"Game over! Winner: team {winner}");

            // Завершаем запись игры
            DataCollector.Instance?.EndGame(winner);
        }
    }

    /// <summary>
    /// Старая простая стратегия (оставлена для обратной совместимости)
    /// </summary>
    private IEnumerator RunSimpleAITurn()
    {
        var teamPieces = BoardManager.Instance.GetAllPiecesForTeam(activeSettings.Team)
            .Select(go => go.GetComponent<PieceComponent>())
            .Where(pc => pc != null && pc.IsAlive)
            .ToList();

        if (teamPieces.Count == 0) yield break;

        var enemies = BoardManager.Instance.GetAllPiecesForTeam(1 - activeSettings.Team)
            .Select(go => go.GetComponent<PieceComponent>())
            .Where(e => e != null && e.IsAlive)
            .ToList();

        if (enemies.Count == 0)
        {
            LoggerManager.Instance?.LogInfo("No enemies found, skipping AI turn");
            yield break;
        }

        // Сортируем по приоритету
        teamPieces = teamPieces
            .OrderByDescending(pc => ComputeUnitPriority(pc, enemies, BoardManager.Instance.board))
            .ToList();

        LoggerManager.Instance?.LogInfo($"Simple AI: {teamPieces.Count} pieces to process");

        foreach (var pc in teamPieces)
        {
            if (pc == null || !pc.IsAlive) continue;
            if (TurnManager.Instance.currentTeam != activeSettings.Team) break;

            yield return ProcessPieceSimple(pc, enemies);

            if (activeSettings.ActionDelay > 0f) yield return new WaitForSeconds(activeSettings.ActionDelay);
        }
    }

    /// <summary>
    /// Новая Minimax стратегия
    /// </summary>
    private IEnumerator RunMinimaxAITurn()
    {
        if (advancedAI == null)
        {
            LoggerManager.Instance?.LogError("AdvancedAI component not initialized!", "AIManager");
            yield return RunSimpleAITurn();
            yield break;
        }

        LoggerManager.Instance?.LogInfo($"=== MINIMAX TURN START (Team: {activeSettings.Team}) ===", "AIManager");

        // Захватываем текущее состояние
        advancedAI.CaptureCurrentState();

        // Настраиваем параметры планирования
        int planningDepth = aiConfig.planningDepth; // На сколько ходов вперед думать
        int maxActions = CalculateMaxActionsBasedOnStamina();

        // Получаем план на несколько ходов
        var turnPlan = advancedAI.FindBestTurnPlan(planningDepth, maxActions);

        if (turnPlan.Count == 0)
        {
            LoggerManager.Instance?.LogWarning("Minimax returned no valid plan, falling back to simple AI");
            yield return RunSimpleAITurn();
            yield break;
        }

        LoggerManager.Instance?.LogInfo($"Executing {turnPlan.Count} planned actions (thought {planningDepth} moves ahead)", "AIManager");

        // Выполняем план (заменяем прежнюю логику)
        int actionsExecuted = 0;
        for (int p = 0; p < turnPlan.Count; p++)
        {
            // Проверяем, что все еще наш ход
            if (TurnManager.Instance.currentTeam != activeSettings.Team)
            {
                LoggerManager.Instance?.LogWarning("Turn changed during AI execution!");
                break;
            }

            // Проверяем стамину
            if (TurnManager.Instance.GetCurrentStamina() <= 1)
            {
                LoggerManager.Instance?.LogInfo("Out of stamina, stopping plan execution");
                break;
            }

            // Обновляем состояние перед поиском
            advancedAI.CaptureCurrentState();

            // Запускаем поиск и берем SearchInfo (содержит BestMove, NodesVisited, SearchTime и т.д.)
            var searchInfo = advancedAI.FindBestMove();
            if (searchInfo == null || searchInfo.BestMove.Equals(default(GameMove)))
            {
                LoggerManager.Instance?.LogWarning("Minimax returned no move during plan execution, breaking.");
                break;
            }

            var chosenMove = searchInfo.BestMove;

            LoggerManager.Instance?.LogInfo($"Executing planned action {actionsExecuted + 1}/{turnPlan.Count}: {chosenMove}", "AIManager");

            // Выполняем ход используя найденный SearchInfo (ExecuteBestMove уже есть).
            yield return advancedAI.ExecuteBestMove(searchInfo);

            actionsExecuted++;

            // Пауза между действиями
            if (activeSettings.ActionDelay > 0f)
                yield return new WaitForSeconds(activeSettings.ActionDelay);
        }

        LoggerManager.Instance?.LogInfo($"Plan execution complete: {actionsExecuted} actions executed", "AIManager");

        // Если осталась стамина, можно добавить быстрые действия
        if (TurnManager.Instance.GetCurrentStamina() > 5 && actionsExecuted < maxActions)
        {
            LoggerManager.Instance?.LogInfo($"Significant stamina remaining ({TurnManager.Instance.GetCurrentStamina()}), planning additional quick actions");
            yield return ExecuteQuickAdditionalActions();
        }
    }

    /// <summary>
    /// Выполнить быстрые дополнительные действия (не планируя далеко вперед)
    /// </summary>
    private IEnumerator ExecuteQuickAdditionalActions()
    {
        int quickActions = 0;
        int maxQuickActions = 2;

        while (quickActions < maxQuickActions && TurnManager.Instance.GetCurrentStamina() > 3)
        {
            // Используем упрощенный поиск для быстрых действий
            advancedAI.CaptureCurrentState(); // Обновляем состояние

            // Ищем один хороший ход (быстро)
            var quickMove = advancedAI.FindQuickMove();
            if (quickMove.Equals(default(GameMove)))
                break;

            LoggerManager.Instance?.LogInfo($"Quick action {quickActions + 1}: {quickMove}", "AIManager");

            yield return advancedAI.ExecuteSingleMove(quickMove);
            quickActions++;

            if (activeSettings.ActionDelay > 0f)
                yield return new WaitForSeconds(activeSettings.ActionDelay * 0.5f); // Быстрее
        }

        if (quickActions > 0)
        {
            LoggerManager.Instance?.LogInfo($"Executed {quickActions} quick additional actions", "AIManager");
        }
    }

    /// <summary>
    /// Рассчитать максимальное количество действий на основе стамины
    /// </summary>
    private int CalculateMaxActionsBasedOnStamina()
    {
        int stamina = TurnManager.Instance.GetCurrentStamina();

        // Оценка минимальной стоимости действия (если у всех фигур minCost == 1, то 1)
        int minCostPerAction = 1;
        var allPieces = BoardManager.Instance.GetAllPiecesForTeam(activeSettings.Team)
                            .Select(go => go.GetComponent<PieceComponent>())
                            .Where(p => p != null);
        foreach (var p in allPieces)
            minCostPerAction = Mathf.Min(minCostPerAction, Mathf.Max(1, Mathf.Min(p.GetMoveCost(), p.GetAttackCost())));

        int estimatedActions = Mathf.Max(1, stamina / Mathf.Max(1, minCostPerAction));

        // Ограничиваем сверху для производительности, но увеличим предел
        return Mathf.Min(estimatedActions, 10); // теперь максимум 10 действий (или подберите значение)
    }

    /// <summary>
    /// Старая логика обработки фигуры (для Simple стратегии)
    /// </summary>
    private IEnumerator ProcessPieceSimple(PieceComponent pc, List<PieceComponent> enemies)
    {
        LoggerManager.Instance?.LogInfo($"Processing {pc.GetDisplayName()} at {pc.boardPosition}", "SimpleAI");

        // 1. Проверяем навыки (если разрешены)
        //if (GameSettings.Instance.enableSkills && activeSettings.EnableSkillUsage)
        //{
        //    bool skillUsed = TryUseSkills(pc);
        //    if (skillUsed)
        //    {
        //        // Если использовали скилл, пропускаем остальные действия
        //        yield break;
        //    }
        //}

        // 2. Ищем ближайшего живого врага
        var nearest = FindNearest(pc, enemies.Where(e => e != null && e.IsAlive).ToList());
        if (nearest == null)
        {
            LoggerManager.Instance?.LogInfo($"No alive enemies found for {pc.GetDisplayName()}");
            yield break;
        }

        LoggerManager.Instance?.LogInfo($"Nearest alive enemy for {pc.GetDisplayName()}: {nearest.GetDisplayName()} at {nearest.boardPosition}");

        // 3. Проверяем возможность атаки
        if (IsTargetInAttackRange(pc, nearest) && TurnManager.Instance.HasEnoughStamina(pc.GetAttackCost()))
        {
            // ПРОВЕРКА: жива ли цель перед началом атаки
            if (!nearest.IsAlive)
            {
                LoggerManager.Instance?.LogInfo($"Target {nearest.GetDisplayName()} is already dead, skipping");
                yield break;
            }

            // Атака
            TurnManager.Instance.SpendStamina(pc.GetAttackCost());

            int prevHP = nearest.GetCurrentHealth();
            int damage = pc.GetDamage();
            AttackType atkType = pc.GetAttackType();

            LoggerManager.Instance?.LogAction($"attack {nearest.GetDisplayName()} dmg={damage} type={atkType}", pc.GetDisplayName());

            // Запускаем анимацию
            //pc.StartAttack(nearest.gameObject);
            //yield return new WaitForSeconds(0.5f);

            // ПРОВЕРКА: жива ли цель после анимации
            if (nearest == null || !nearest.IsAlive)
            {
                LoggerManager.Instance?.LogInfo($"Target died during attack animation");
                pc.hasMoved = true;
                yield break;
            }

            nearest.TakeDamageOfType(damage, atkType);

            // Пополняем заряд ульты (только если урон был нанесен)
            if (nearest.GetCurrentHealth() < prevHP)
                pc?.Ultimates?.AddChargeFromHit();

            if (nearest.GetCurrentHealth() <= 0)
                LoggerManager.Instance?.LogInfo($"{nearest.GetDisplayName()} погибает");

            // Обновление UI
            EnemyInfoPanel.Instance?.Refresh();

            pc.hasMoved = true;
            yield break;
        }

        // 4. Если не можем атаковать, пытаемся переместиться
        if (TurnManager.Instance.HasEnoughStamina(pc.GetMoveCost()))
        {
            var moveObjs = pc.GetAvailableTiles(pc.boardPosition, BoardManager.Instance.board);
            TileComponent bestTile = null;
            float bestDist = float.MaxValue;
            Vector2Int targetPos = nearest.boardPosition;

            foreach (var obj in moveObjs)
            {
                if (obj == null) continue;
                TileComponent tile = obj.GetComponent<TileComponent>();
                if (tile == null) continue;

                if (tile.currentPiece != null && tile.currentPiece != pc.gameObject) continue;
                if (tile.boardPosition == pc.boardPosition) continue;

                float d = Vector2Int.Distance(tile.boardPosition, targetPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestTile = tile;
                }
            }

            if (bestTile != null)
            {
                // Выполняем движение
                Vector2Int prevPos = pc.boardPosition;
                TileComponent prevTile = BoardManager.Instance.FindTileByPosition(prevPos);

                TurnManager.Instance.SpendStamina(pc.GetMoveCost());

                LoggerManager.Instance?.LogAction($"move {prevPos} -> {bestTile.boardPosition}", pc.GetDisplayName());

                Vector3 targetWorld = bestTile.transform.position;
                targetWorld.y = pc.transform.position.y;
                pc.SetPosition(targetWorld, 1.1f);

                if (prevTile != null && prevTile.currentPiece == pc.gameObject)
                    prevTile.currentPiece = null;

                bestTile.currentPiece = pc.gameObject;
                pc.hasMoved = true;

                // Проверяем, можем ли теперь атаковать
                yield return new WaitForSeconds(0.3f);

                if (IsTargetInAttackRange(pc, nearest) && TurnManager.Instance.HasEnoughStamina(pc.GetAttackCost()))
                {
                    TurnManager.Instance.SpendStamina(pc.GetAttackCost());

                    int prevHP2 = nearest.GetCurrentHealth();
                    int damage2 = pc.GetDamage();
                    AttackType atkType2 = pc.GetAttackType();

                    LoggerManager.Instance?.LogAction($"attack {nearest.GetDisplayName()} dmg={damage2} type={atkType2}", pc.GetDisplayName());

                    nearest.TakeDamageOfType(damage2, atkType2);

                    if (nearest.GetCurrentHealth() < prevHP2)
                        pc?.Ultimates?.AddChargeFromHit();
                }
            }
        }
    }

    private PieceComponent FindNearest(PieceComponent from, List<PieceComponent> candidates)
    {
        PieceComponent best = null;
        float bestDist = float.MaxValue;
        Vector2Int posFrom = from.boardPosition;
        foreach (var c in candidates)
        {
            if (c == null || !c.IsAlive) continue;
            float d = Vector2Int.Distance(posFrom, c.boardPosition);
            if (d < bestDist)
            {
                bestDist = d;
                best = c;
            }
        }
        return best;
    }

    private bool IsTargetInAttackRange(PieceComponent pc, PieceComponent target)
    {
        if (pc == null || target == null || pc.data == null) return false;
        if (pc.data.attackPattern == null) return false;

        var board = BoardManager.Instance.board;
        var tiles = pc.data.attackPattern.GetAttackableTiles(pc.boardPosition, board, pc.team);
        if (tiles == null || tiles.Count == 0) return false;

        foreach (var t in tiles)
        {
            if (t == null) continue;
            var tc = t.GetComponent<TileComponent>();
            if (tc == null) continue;
            if (tc.boardPosition == target.boardPosition) return true;
        }
        return false;
    }

    // Оценка приоритета юнита для хода
    private float ComputeUnitPriority(PieceComponent pc, List<PieceComponent> enemies, TileComponent[,] board)
    {
        if (pc == null || enemies == null || enemies.Count == 0) return 0f;

        bool canAttackAny = false;
        foreach (var e in enemies)
        {
            if (e == null) continue;
            if (IsTargetInAttackRange(pc, e)) { canAttackAny = true; break; }
        }

        float score = 0f;
        if (canAttackAny) score += 200f;

        float bestDist = float.MaxValue;
        foreach (var e in enemies)
        {
            if (e == null) continue;
            float d = Vector2Int.Distance(pc.boardPosition, e.boardPosition);
            if (d < bestDist) bestDist = d;
        }

        score += Mathf.Max(0f, 80f - bestDist * 10f);

        float hpRatio = pc.GetMaxHealth() > 0 ? (float)pc.GetCurrentHealth() / pc.GetMaxHealth() : 1f;
        if (hpRatio < 0.35f) score -= 100f;

        score += Mathf.Max(0f, 30f - pc.GetMoveCost());
        score += pc.GetDamage() * 2;

        return score;
    }

    /// <summary>
    /// Обновить конфигурацию на лету (например, из меню)
    /// </summary>
    public void UpdateConfiguration(AIConfigSO newConfig)
    {
        if (newConfig == null) return;

        useConfigSO = true;
        aiConfig = newConfig;
        CalculateActiveSettings();

        // Переинициализируем AI если нужно
        if (activeSettings.Strategy == AIStrategy.Minimax)
        {
            if (advancedAI == null)
            {
                InitializeAI();
            }
            else
            {
                // Можно обновить настройки AdvancedAI
                Destroy(advancedAI);
                InitializeAI();
            }
        }

        Debug.Log($"AIManager configuration updated from {newConfig.name}");
    }

    // В AIManager.cs добавить:
    private string GetConfigString(int team)
    {
        if (team == aiTeam)
        {
            return $"Minimax_d{activeSettings.SearchDepth}_tt{activeSettings.UseTranspositionTable}_id{activeSettings.UseIterativeDeepening}";
        }
        else
        {
            // Получить конфиг противника (нужно реализовать или передать через GameManager)
            return "OpponentConfig";
        }
    }

    private bool IsGameOver()
    {
        // Проверить через BoardManager или GameState
        return GameManager.Instance.IsGameOver();
    }

    private int DetermineWinner()
    {
        // Определить победителя (0 - белые, 1 - черные)
        // Можно использовать GameState.WinningTeam или проверку королей
        return GameState.Instance?.WinningTeam ?? -1;
    }

    /// <summary>
    /// Включить/выключить использование навыков
    /// </summary>
    public void SetSkillUsage(bool enabled)
    {
        activeSettings.EnableSkillUsage = enabled;
        if (advancedAI != null)
        {
            advancedAI.enableSkillUsage = enabled;
        }
    }

    /// <summary>
    /// Сменить стратегию на лету
    /// </summary>
    public void SwitchStrategy(AIStrategy newStrategy)
    {
        if (activeSettings.Strategy == newStrategy) return;

        activeSettings.Strategy = newStrategy;

        // Уничтожаем старый компонент если был
        if (advancedAI != null)
        {
            Destroy(advancedAI);
            advancedAI = null;
        }

        // Инициализируем новую стратегию
        InitializeAI();

        Debug.Log($"AI strategy switched to: {newStrategy}");
    }
}
