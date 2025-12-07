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

        // Завершаем ход
        TurnManager.Instance.EndTurn();
        busy = false;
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

        // Сбрасываем историю в начале хода
        advancedAI.ResetHistoryForNewTurn();

        LoggerManager.Instance?.LogInfo($"=== MINIMAX TURN START (Team: {activeSettings.Team}) ===", "AIManager");

        // Захватываем текущее состояние
        advancedAI.CaptureCurrentState();

        // Настраиваем параметры планирования
        int planningDepth = 3; // На сколько ходов вперед думать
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

        // Выполняем план
        int actionsExecuted = 0;
        foreach (var move in turnPlan)
        {
            // Проверяем, что все еще наш ход
            if (TurnManager.Instance.currentTeam != activeSettings.Team)
            {
                LoggerManager.Instance?.LogWarning("Turn changed during AI execution!");
                yield break;
            }

            // Проверяем стамину
            if (TurnManager.Instance.GetCurrentStamina() <= 1)
            {
                LoggerManager.Instance?.LogInfo("Out of stamina, stopping plan execution");
                break;
            }

            LoggerManager.Instance?.LogInfo($"Executing planned action {actionsExecuted + 1}/{turnPlan.Count}: {move}", "AIManager");

            // Выполняем ход
            yield return advancedAI.ExecuteSingleMove(move);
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

        // Оценка: средняя стоимость хода ~4 стамины
        int estimatedActions = Mathf.Max(1, stamina / 4);

        // Ограничиваем сверху для производительности
        return Mathf.Min(estimatedActions, 5); // Максимум 5 действий за ход
    }

    /// <summary>
    /// Найти расстояние до ближайшего врага
    /// </summary>
    private float FindNearestDistance(PieceComponent piece, List<PieceComponent> enemies)
    {
        float minDist = float.MaxValue;
        foreach (var enemy in enemies)
        {
            float dist = Vector2Int.Distance(piece.boardPosition, enemy.boardPosition);
            if (dist < minDist) minDist = dist;
        }
        return minDist == float.MaxValue ? 100f : minDist;
    }

    /// <summary>
    /// Проверить, находится ли фигура в зоне атаки любого врага
    /// </summary>
    private bool IsInAttackRangeOfAny(PieceComponent piece, List<PieceComponent> enemies)
    {
        foreach (var enemy in enemies)
        {
            if (IsTargetInAttackRange(enemy, piece)) // Проверяем, может ли враг атаковать эту фигуру
                return true;
        }
        return false;
    }

    /// <summary>
    /// Вспомогательная корутина для движения (исправляет проблему с yield return)
    /// </summary>
    private IEnumerator TryMoveTowardsEnemySimpleCoroutine(PieceComponent piece, PieceComponent targetEnemy)
    {
        yield return StartCoroutine(TryMoveTowardsEnemySimple(piece, targetEnemy));
    }

    /// <summary>
    /// Исправленная версия TryMoveTowardsEnemySimple (без bool возврата)
    /// </summary>
    private IEnumerator TryMoveTowardsEnemySimple(PieceComponent piece, PieceComponent targetEnemy)
    {
        if (!TurnManager.Instance.HasEnoughStamina(piece.GetMoveCost()))
        {
            LoggerManager.Instance?.LogWarning($"Not enough stamina for move: {piece.GetDisplayName()}", "SimpleAI");
            yield break;
        }

        var availableTiles = piece.GetAvailableTiles(piece.boardPosition, BoardManager.Instance.board);
        TileComponent bestTile = null;
        float bestDist = float.MaxValue;
        Vector2Int targetPos = targetEnemy.boardPosition;

        foreach (var obj in availableTiles)
        {
            if (obj == null) continue;
            TileComponent tile = obj.GetComponent<TileComponent>();
            if (tile == null) continue;

            // Пропускаем занятые клетки
            if (tile.currentPiece != null && tile.currentPiece != piece.gameObject) continue;
            if (tile.boardPosition == piece.boardPosition) continue;

            float dist = Vector2Int.Distance(tile.boardPosition, targetPos);
            if (dist < bestDist)
            {
                bestDist = dist;
                bestTile = tile;
            }
        }

        if (bestTile != null)
        {
            // Выполняем движение
            TurnManager.Instance.SpendStamina(piece.GetMoveCost());

            Vector2Int prevPos = piece.boardPosition;
            TileComponent prevTile = BoardManager.Instance.FindTileByPosition(prevPos);

            LoggerManager.Instance?.LogAction($"simple move {prevPos} -> {bestTile.boardPosition}", piece.GetDisplayName());

            Vector3 targetWorld = bestTile.transform.position;
            targetWorld.y = piece.transform.position.y;
            piece.SetPosition(targetWorld, 1.1f);

            if (prevTile != null && prevTile.currentPiece == piece.gameObject)
                prevTile.currentPiece = null;

            bestTile.currentPiece = piece.gameObject;
            piece.hasMoved = true;
        }
        else
        {
            LoggerManager.Instance?.LogInfo($"No valid move found for {piece.GetDisplayName()}", "SimpleAI");
        }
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

    /// <summary>
    /// Попытаться использовать навыки (упрощенная версия)
    /// </summary>
    //private bool TryUseSkills(PieceComponent pc)
    //{
    //    // Упрощенная версия использования навыков
    //    // Можно расширить при необходимости
    //
    //    if (pc.Skills == null || pc.Ultimates == null) return false;
    //
    //    // Проверяем ультимейты
    //    if (pc.Ultimates.CanUse())
    //    {
    //        // Ищем цель для ульты
    //        var enemies = BoardManager.Instance.GetAllPiecesForTeam(1 - activeSettings.Team)
    //            .Select(go => go.GetComponent<PieceComponent>())
    //            .Where(e => e != null && e.IsAlive)
    //            .ToList();
    //
    //        foreach (var enemy in enemies)
    //        {
    //            // Простая логика - используем ульту на первого найденного врага
    //            bool used = pc.Ultimates.TryUse(enemy.boardPosition, BoardManager.Instance.board);
    //            if (used)
    //            {
    //                pc.hasMoved = true;
    //                LoggerManager.Instance?.LogAction($"used ultimate on {enemy.GetDisplayName()}", pc.GetDisplayName());
    //                return true;
    //            }
    //        }
    //    }
    //
    //    return false;
    //}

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

    private bool IsInsideBoard(Vector2Int pos)
    {
        var mover = PieceMover_NewInput.Instance;
        if (mover == null || mover.board == null) return false;
        return pos.x >= 0 && pos.x < mover.board.GetLength(0) && pos.y >= 0 && pos.y < mover.board.GetLength(1);
    }

    // В AIManager (помести в класс)
    private bool IsInsideBoard(Vector2Int pos, TileComponent[,] board)
    {
        var mover = PieceMover_NewInput.Instance;
        if (mover == null || mover.board == null) return false;
        return pos.x >= 0 && pos.x < board.GetLength(0) && pos.y >= 0 && pos.y < board.GetLength(1);
    }

    private bool IsPosWithinAttackPattern(PieceComponent user, Vector2Int castPos, TileComponent[,] board, bool includeSelf)
    {
        if (user == null || user.data == null || user.data.attackPattern == null) return true; // если нет паттерна — позволяем
        var atk = user.data.attackPattern.GetAttackableTiles(user.boardPosition, board, user.team, includeSelf);
        if (atk == null || atk.Count == 0) return false;
        foreach (var go in atk)
        {
            if (go == null) continue;
            var tc = go.GetComponent<TileComponent>();
            if (tc == null) continue;
            if (tc.boardPosition == castPos) return true;
        }
        return false;
    }

    /// <summary>
    /// Возвращает набор возможных позиций кастования (castPos) для того, чтобы при касте скилл
    /// попал по цели targetPos. Работает для твоих типов скиллов: AOE, Linear, SingleTarget.
    /// </summary>
    private List<Vector2Int> GetCandidateCastPositionsForTarget(SkillSO skill, PieceComponent user, Vector2Int targetPos, TileComponent[,] board, HashSet<Vector2Int> attackableSet = null)
    {
        var result = new List<Vector2Int>();
        if (skill == null || user == null || board == null) return result;

        bool UseSet() => attackableSet != null;

        int w = board.GetLength(0);
        int h = board.GetLength(1);

        // Локальный helper: проверка позиции с учётом attackableSet (если он есть) или fallback
        bool PositionAllowed(Vector2Int pos)
        {
            if (!IsInsideBoard(pos, board)) return false;
            if (UseSet()) return attackableSet.Contains(pos);
            return IsPosWithinAttackPattern(user, pos, board, skill.canTargetSelf);
        }

        // --- Single-target: просто целевая клетка (учитываем canTargetSelf внутри CanUse) ---
        if (skill is SingleTargetSkillSO || skill is SingleTargetUltimateSkillSO)
        {
            if (PositionAllowed(targetPos))
                result.Add(targetPos);
            return result;
        }

        // --- AOE (центральный + радиальные вдоль 4+-4 диагоналей) ---
        if (skill is AOESkillSO aoe)
        {
            // Добавляем сам центр, если разрешено
            if (PositionAllowed(targetPos))
                result.Add(targetPos);

            Vector2Int[] straightDirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            Vector2Int[] diagonalDirs = { new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1) };

            if (aoe.affectStraight)
            {
                int r = Mathf.Max(0, aoe.straightRadius);
                foreach (var dir in straightDirs)
                {
                    for (int i = 1; i <= r; i++)
                    {
                        var pos = targetPos - dir * i;
                        if (!IsInsideBoard(pos, board)) break;
                        if (!PositionAllowed(pos)) continue;
                        result.Add(pos);
                    }
                }
            }

            if (aoe.affectDiagonal)
            {
                int r = Mathf.Max(0, aoe.diagonalRadius);
                foreach (var dir in diagonalDirs)
                {
                    for (int i = 1; i <= r; i++)
                    {
                        var pos = targetPos - dir * i;
                        if (!IsInsideBoard(pos, board)) break;
                        if (!PositionAllowed(pos)) continue;
                        result.Add(pos);
                    }
                }
            }

            return result.Distinct().ToList();
        }

        // AOEUltimateSkillSO (аналогично)
        if (skill is AOEUltimateSkillSO aoeUlt)
        {
            if (PositionAllowed(targetPos)) result.Add(targetPos);

            Vector2Int[] straightDirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            Vector2Int[] diagonalDirs = { new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1) };

            if (aoeUlt.affectStraight)
            {
                int r = Mathf.Max(0, aoeUlt.straightRadius);
                foreach (var dir in straightDirs)
                {
                    for (int i = 1; i <= r; i++)
                    {
                        var pos = targetPos - dir * i;
                        if (!IsInsideBoard(pos, board)) break;
                        if (!PositionAllowed(pos)) continue;
                        result.Add(pos);
                    }
                }
            }

            if (aoeUlt.affectDiagonal)
            {
                int r = Mathf.Max(0, aoeUlt.diagonalRadius);
                foreach (var dir in diagonalDirs)
                {
                    for (int i = 1; i <= r; i++)
                    {
                        var pos = targetPos - dir * i;
                        if (!IsInsideBoard(pos, board)) break;
                        if (!PositionAllowed(pos)) continue;
                        result.Add(pos);
                    }
                }
            }

            return result.Distinct().ToList();
        }

        // --- Linear AOE:
        if (skill is LinearAOESkillSO linear)
        {
            Vector2Int start = user.boardPosition;
            Vector2Int delta = targetPos - start;

            Vector2Int dir;
            if (linear.allowDiagonal)
            {
                dir = new Vector2Int(Mathf.Clamp(delta.x, -1, 1), Mathf.Clamp(delta.y, -1, 1));
                if (dir == Vector2Int.zero) return result;
            }
            else
            {
                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                    dir = new Vector2Int(Mathf.Clamp(delta.x, -1, 1), 0);
                else
                    dir = new Vector2Int(0, Mathf.Clamp(delta.y, -1, 1));
                if (dir == Vector2Int.zero) return result;
            }

            bool isDiag = (Mathf.Abs(dir.x) == 1 && Mathf.Abs(dir.y) == 1);
            int effectiveLen = isDiag ? linear.diagonalLength : linear.length;

            int dist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
            if (dist >= 1 && dist <= effectiveLen)
            {
                if (PositionAllowed(targetPos))
                    result.Add(targetPos);
            }
            return result.Distinct().ToList();
        }

        // Linear ultimate
        if (skill is LinearAOEUltimateSkillSO linearUlt)
        {
            Vector2Int start = user.boardPosition;
            Vector2Int delta = targetPos - start;

            Vector2Int dir;
            if (linearUlt.allowDiagonal)
            {
                dir = new Vector2Int(Mathf.Clamp(delta.x, -1, 1), Mathf.Clamp(delta.y, -1, 1));
                if (dir == Vector2Int.zero) return result;
            }
            else
            {
                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                    dir = new Vector2Int(Mathf.Clamp(delta.x, -1, 1), 0);
                else
                    dir = new Vector2Int(0, Mathf.Clamp(delta.y, -1, 1));
                if (dir == Vector2Int.zero) return result;
            }

            bool isDiag = (Mathf.Abs(dir.x) == 1 && Mathf.Abs(dir.y) == 1);
            int effectiveLen = isDiag ? linearUlt.diagonalLength : linearUlt.length;

            int dist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
            if (dist >= 1 && dist <= effectiveLen)
            {
                if (PositionAllowed(targetPos))
                    result.Add(targetPos);
            }
            return result.Distinct().ToList();
        }

        // fallback
        if (PositionAllowed(targetPos)) result.Add(targetPos);
        return result.Distinct().ToList();
    }

    /// <summary>
    /// Оценивает ожидаемый урон от скилла для одной цели (суммирует все DamageEffect.damageAmount).
    /// Если в скилле нет DamageEffect'ов, возвращает owner.GetDamage() как fallback.
    /// </summary>
    private int EstimateSkillDamage(SkillSO skill, PieceComponent owner)
    {
        if (skill == null) return 0;

        // Если есть эффекты DamageEffect — суммируем их damageAmount (простая оценка)
        if (skill.effects != null && skill.effects.Count > 0)
        {
            int total = skill.effects
                .OfType<DamageEffect>()     // using System.Linq уже должен быть в файле
                .Sum(d => d != null ? d.damageAmount : 0);

            if (total > 0) return total;
        }

        // fallback — используем базовый урон юнита
        return owner != null ? owner.GetDamage() : 0;
    }

    // -------------------- НОВОЕ: эвристика / помощники для AI --------------------

    /// <summary>
    /// Оценивает кандидатное применение скилла/ульт (чем больше — тем лучше).
    /// affected — список поражаемых тайлов для данного castPos (skill.GetAffectedTiles).
    /// basePriority — базовый приоритет из SkillSO.aiPriority (и +200 если ульта).
    /// </summary>
    private int EvaluateCandidate(SkillSO skill, PieceComponent pc, Vector2Int castPos, List<TileComponent> affected, int basePriority, TileComponent[,] board)
    {
        if (pc == null || affected == null) return basePriority;

        int enemiesHit = 0;
        int alliesHit = 0;
        int kills = 0;
        int sumEnemyValue = 0;

        // Оцениваем ожидаемый урон от скилла (на одну цель)
        int estDamage = EstimateSkillDamage(skill, pc);

        foreach (var t in affected)
        {
            if (t == null || t.currentPiece == null) continue;
            var tp = t.currentPiece.GetComponent<PieceComponent>();
            if (tp == null || !tp.IsAlive) continue;

            if (tp.team != pc.team)
            {
                enemiesHit++;
                sumEnemyValue += GetUnitValue(tp);
                if (tp.GetCurrentHealth() <= estDamage)
                    kills++;
            }
            else
            {
                alliesHit++;
            }
        }

        // Риск — сколько вражеских юнитов вокруг castPos (8-окрестность)
        int retaliation = CountEnemiesNearPosition(castPos, pc.team, board);

        float hpRatio = (pc.GetMaxHealth() > 0) ? (float)pc.GetCurrentHealth() / pc.GetMaxHealth() : 1f;
        bool lowHP = hpRatio < 0.30f;

        int score = basePriority;
        score += enemiesHit * weightEnemies;
        score += kills * weightKills;
        score += sumEnemyValue * weightValue;
        score -= alliesHit * weightAlliesPenalty;
        score -= retaliation * weightRetaliation;
        if (skill.isUltimate) score += weightUltimateBonus;
        if (lowHP) score -= weightLowHpPenalty;

        if (enemiesHit == 0 && alliesHit > 0)
            score -= 100;

        return score;
    }

    /// <summary>
    /// Простейшая эвристическая "ценность" юнита. Король/важ. юниты более ценны.
    /// Подставляй свои правила (KingComponent, теги, типы и т.д.)
    /// </summary>
    private int GetUnitValue(PieceComponent pc)
    {
        if (pc == null) return 0;
        // Если есть специальный тип KingComponent — делаем большой вес
        if (pc is KingComponent) return 200;
        // Можно добавить другие типы (Rook, Queen) по большей ценности
        // fallback — стандартное значение
        return 30;
    }

    /// <summary>
    /// Считает количество вражеских юнитов в соседних клетках (8-окрестность) от pos.
    /// Это грубая оценка того, сколько может "отвечать" на наступление.
    /// </summary>
    private int CountEnemiesNearPosition(Vector2Int pos, int myTeam, TileComponent[,] board)
    {
        if (board == null) return 0;
        int maxX = board.GetLength(0);
        int maxY = board.GetLength(1);
        int count = 0;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = pos.x + dx;
                int ny = pos.y + dy;
                if (nx < 0 || nx >= maxX || ny < 0 || ny >= maxY) continue;
                var tile = board[nx, ny];
                if (tile == null || tile.currentPiece == null) continue;
                var pc = tile.currentPiece.GetComponent<PieceComponent>();
                if (pc != null && pc.IsAlive && pc.team != myTeam) count++;
            }
        }
        return count;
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
