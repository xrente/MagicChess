// AdvancedAI.cs - новый файл
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class AdvancedAI : MonoBehaviour
{
    [Header("AI Configuration")]
    public int aiTeam = 1;
    public EvaluationWeights evaluationWeights;

    [Header("Search Settings")]
    public int searchDepth = 3;
    public float timeLimitMs = 2000f;
    public bool useIterativeDeepening = true;
    public bool useTranspositionTable = true;

    [Header("Behavior")]
    public bool enableSkillUsage = false; // Для ВКР можно отключить скиллы
    public float actionDelay = 0.35f;

    // Компоненты
    private MinimaxAI minimaxAI;
    private PositionEvaluator evaluator;

    private bool isInitialized = false;
    private GameState currentState;

    private MoveHistory moveHistory = new MoveHistory();
    private SimpleStrategicGoals strategicGoals = new SimpleStrategicGoals();

    void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (isInitialized) return;

        // Используем переданные веса или создаем сбалансированные
        if (evaluationWeights == null)
        {
            Debug.LogWarning("EvaluationWeights not assigned, using balanced preset");
            evaluationWeights = EvaluationWeights.CreateBalanced();
        }

        evaluator = new PositionEvaluator(evaluationWeights);
        minimaxAI = new MinimaxAI(
            evaluator: evaluator,
            depth: searchDepth,
            iterativeDeepening: useIterativeDeepening,
            timeLimitMs: timeLimitMs,
            useTT: useTranspositionTable
        );

        isInitialized = true;
        Debug.Log($"AdvancedAI initialized for team {aiTeam}, depth {searchDepth}");
    }

    /// <summary>
    /// Найти лучший ход для текущего состояния
    /// </summary>
    public MinimaxAI.SearchInfo FindBestMove()
    {
        if (currentState == null)
        {
            Debug.LogError("GameState not captured! Call CaptureCurrentState first.");
            return null;
        }

        // Проверяем, что это ход ИИ
        if (currentState.CurrentTeam != aiTeam)
        {
            Debug.LogWarning($"Not AI's turn. Current team: {currentState.CurrentTeam}, AI team: {aiTeam}");
            return null;
        }

        var searchInfo = minimaxAI.FindBestMove(currentState, aiTeam);

        // Логируем информацию о поиске
        LoggerManager.Instance?.LogInfo($"Minimax search: {searchInfo}", "AdvancedAI");
        LoggerManager.Instance?.LogInfo($"Best move: {searchInfo.BestMove}, Score: {searchInfo.BestScore:F2}", "AdvancedAI");

        return searchInfo;
    }

    // В AdvancedAI.cs добавляем новый метод:
    /// <summary>
    /// Выполнить одиночный ход (без захвата состояния)
    /// </summary>
    public IEnumerator ExecuteSingleMove(GameMove move)
    {
        if (move.Equals(default(GameMove)))
        {
            LoggerManager.Instance?.LogWarning("Invalid move passed to ExecuteSingleMove", "AdvancedAI");
            yield break;
        }

        LoggerManager.Instance?.LogAction($"Executing single move: {move}", "AdvancedAI");

        // Находим реальную фигуру
        var fromTile = BoardManager.Instance.FindTileByPosition(move.From);
        if (fromTile == null || fromTile.currentPiece == null)
        {
            LoggerManager.Instance?.LogError($"No piece at position {move.From}", "AdvancedAI");
            yield break;
        }

        var piece = fromTile.currentPiece.GetComponent<PieceComponent>();
        if (piece == null || piece.team != aiTeam || !piece.IsAlive)
        {
            LoggerManager.Instance?.LogError($"Invalid piece at {move.From}", "AdvancedAI");
            yield break;
        }

        // ПРОВЕРЯЕМ AttackPatternSO перед выполнением
        if (piece.data.attackPattern == null)
        {
            LoggerManager.Instance?.LogError(
                $"Фигура {piece.GetDisplayName()} не имеет AttackPatternSO!",
                "AdvancedAI");
            yield break;
        }

        // Для пешек дополнительная валидация
        if (piece.data.pieceType == PieceType.Pawn && move.Type == GameMove.MoveType.Attack)
        {
            if (!IsValidPawnAttack(piece, move.To))
            {
                LoggerManager.Instance?.LogError(
                    $"Отменяем невалидную атаку пешки",
                    "AdvancedAI");
                yield break;
            }
        }

        //// Проверяем, что фигура еще не ходила
        //if (piece.hasMoved)
        //{
        //    LoggerManager.Instance?.LogWarning($"Piece {piece.GetDisplayName()} already moved this turn", "AdvancedAI");
        //    yield break;
        //}

        // Выполняем ход в зависимости от типа
        switch (move.Type)
        {
            case GameMove.MoveType.Move:
                yield return ExecuteMovement(piece, move.To);
                break;

            case GameMove.MoveType.Attack:
                yield return ExecuteAttack(piece, move.To);
                break;

            default:
                LoggerManager.Instance?.LogWarning($"Unsupported move type: {move.Type}", "AdvancedAI");
                yield break;
        }

        // Записываем в историю
        moveHistory.RecordMove(piece.GetInstanceID(), move.From, move.To);
    }

    // Также нужно обновить существующий ExecuteBestMove чтобы использовать ту же логику:
    public IEnumerator ExecuteBestMove(MinimaxAI.SearchInfo searchInfo)
    {
        if (searchInfo == null || searchInfo.BestMove.Equals(default(GameMove)))
        {
            LoggerManager.Instance?.LogWarning("No valid move found by Minimax", "AdvancedAI");
            yield break;
        }

        yield return ExecuteSingleMove(searchInfo.BestMove);
    }

    // В методе оценки хода добавляем штраф:
    private float EvaluateMoveWithHistory(GameMove move, GameState state, int team)
    {
        float score = EvaluateMoveBasic(move, state, team);
        score += GetMovementGoalBonus(state.GetPieceAt(move.From), move.To, state, team);

        // Добавляем штрафы из истории
        var piece = state.GetPieceAt(move.From);
        if (piece != null)
        {
            // Штраф за бесполезные движения
            float historyPenalty = moveHistory.GetUselessMovePenalty(piece.Id, move.To);
            score += historyPenalty;

            // Дополнительный штраф если фигура только что была на этой клетке
            if (moveHistory.WasRecentlyAtPosition(piece.Id, move.To))
                score -= 20f;
        }

        return score;
    }

    // В AdvancedAI.cs добавляем:
    /// <summary>
    /// Базовая оценка хода
    /// </summary>
    private float EvaluateMoveBasic(GameMove move, GameState state, int team)
    {
        float score = 0f;
        var piece = state.GetPieceAt(move.From);

        if (piece == null) return 0f;

        // 1. Атаки ценятся выше
        if (move.Type == GameMove.MoveType.Attack)
        {
            var target = state.GetPieceAt(move.To);
            if (target != null && target.Team != team)
            {
                // MVV-LVA: Most Valuable Victim - Least Valuable Aggressor
                float attackerValue = GetPieceValue(piece);
                float targetValue = GetPieceValue(target);
                score += (targetValue * 10f) - (attackerValue * 0.1f);

                // Бонус за атаку короля
                if (target.Type == PieceType.King)
                    score += 500f;

                // Бонус за добивание
                if (target.Health <= piece.Damage)
                    score += targetValue * 0.5f;
            }
        }

        // 2. Движение к врагам
        if (move.Type == GameMove.MoveType.Move)
        {
            // Приближение к ближайшему врагу
            float minDistBefore = GetMinDistanceToEnemies(piece.Position, state, team);
            float minDistAfter = GetMinDistanceToEnemies(move.To, state, team);

            if (minDistAfter < minDistBefore)
                score += (minDistBefore - minDistAfter) * 3f;

            // Контроль центра
            if (IsCenterSquare(move.To))
                score += 15f;
        }

        // 3. Штраф за выход фигуры под атаку
        if (WouldMoveIntoAttack(move, state, team))
            score -= 30f;

        return score;
    }

    /// <summary>
    /// Найти короля команды
    /// </summary>
    private PieceState FindKing(GameState state, int team)
    {
        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (piece.Type == PieceType.King)
                return piece;
        }
        return null;
    }

    /// <summary>
    /// Бонус за движение к стратегической цели
    /// </summary>
    private float GetMovementGoalBonus(PieceState piece, Vector2Int targetPos, GameState state, int team)
    {
        float bonus = 0f;

        // 1. Движение к вражескому королю
        var enemyKing = FindKing(state, 1 - team);
        if (enemyKing != null)
        {
            float distBefore = Vector2Int.Distance(piece.Position, enemyKing.Position);
            float distAfter = Vector2Int.Distance(targetPos, enemyKing.Position);

            if (distAfter < distBefore)
                bonus += (distBefore - distAfter) * 5f;

            // Особый бонус за приближение вплотную
            if (distAfter <= 2f)
                bonus += 20f;
        }

        // 2. Защита своего короля
        var myKing = FindKing(state, team);
        if (myKing != null)
        {
            float distToKing = Vector2Int.Distance(targetPos, myKing.Position);
            if (distToKing <= 2f && piece.Type != PieceType.King)
                bonus += 10f; // Защитная позиция
        }

        // 3. Контроль центра
        if (IsCenterSquare(targetPos))
            bonus += 8f;

        // 4. Развитие фигур (выход с начальных позиций)
        if (IsStartingPosition(piece.Position) && !IsStartingPosition(targetPos))
            bonus += 5f;

        return bonus;
    }

    /// <summary>
    /// Найти минимальное расстояние до врагов
    /// </summary>
    private float GetMinDistanceToEnemies(Vector2Int position, GameState state, int team)
    {
        float minDist = float.MaxValue;
        var enemies = state.GetOpponentPieces(team);

        foreach (var enemy in enemies)
        {
            float dist = Vector2Int.Distance(position, enemy.Position);
            if (dist < minDist)
                minDist = dist;
        }

        return minDist == float.MaxValue ? 10f : minDist;
    }

    /// <summary>
    /// Проверить, является ли клетка центральной
    /// </summary>
    private bool IsCenterSquare(Vector2Int pos)
    {
        return pos.x >= 2 && pos.x <= 5 && pos.y >= 2 && pos.y <= 5;
    }

    /// <summary>
    /// Проверить, находится ли фигура на начальной позиции
    /// </summary>
    private bool IsStartingPosition(Vector2Int pos)
    {
        // Начальные позиции для белых (y=0,1) и черных (y=6,7)
        return pos.y <= 1 || pos.y >= 6;
    }

    /// <summary>
    /// Проверить, выходит ли ход под атаку
    /// </summary>
    private bool WouldMoveIntoAttack(GameMove move, GameState state, int team)
    {
        if (move.Type != GameMove.MoveType.Move) return false;

        // Симулируем ход
        var simulatedState = state.Clone();
        var piece = simulatedState.GetPieceAt(move.From);

        if (piece == null) return false;

        // Перемещаем фигуру
        simulatedState.Board[piece.Position.x, piece.Position.y] = null;
        piece.Position = move.To;
        simulatedState.Board[move.To.x, move.To.y] = piece;

        // Проверяем, атакована ли теперь эта клетка
        var enemies = simulatedState.GetOpponentPieces(team);
        foreach (var enemy in enemies)
        {
            var attackPositions = MoveGenerator.GenerateAttackPositions(simulatedState, enemy);
            if (attackPositions.Contains(move.To))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Выполнить перемещение
    /// </summary>
    private IEnumerator ExecuteMovement(PieceComponent piece, Vector2Int targetPos)
    {
        // Проверяем стамину
        if (!TurnManager.Instance.HasEnoughStamina(piece.GetMoveCost()))
        {
            LoggerManager.Instance?.LogWarning($"Not enough stamina for move: {piece.GetDisplayName()}", "AdvancedAI");
            yield break;
        }

        // Находим целевую клетку
        var targetTile = BoardManager.Instance.FindTileByPosition(targetPos);
        if (targetTile == null || targetTile.currentPiece != null)
        {
            LoggerManager.Instance?.LogWarning($"Invalid target tile at {targetPos}", "AdvancedAI");
            yield break;
        }

        // Получаем доступные клетки для движения
        var availableTiles = piece.GetAvailableTiles(piece.boardPosition, BoardManager.Instance.board);
        bool canMove = false;

        foreach (var tileObj in availableTiles)
        {
            var tileComp = tileObj.GetComponent<TileComponent>();
            if (tileComp != null && tileComp.boardPosition == targetPos)
            {
                canMove = true;
                break;
            }
        }

        if (!canMove)
        {
            LoggerManager.Instance?.LogWarning($"Move not allowed by movement pattern: {piece.GetDisplayName()}", "AdvancedAI");
            yield break;
        }

        // Выполняем движение
        TurnManager.Instance.SpendStamina(piece.GetMoveCost());

        Vector3 targetWorld = targetTile.transform.position;
        targetWorld.y = piece.transform.position.y;

        // Сохраняем старые позиции
        Vector2Int prevPos = piece.boardPosition;
        TileComponent prevTile = BoardManager.Instance.FindTileByPosition(prevPos);

        LoggerManager.Instance?.LogAction($"move {prevPos} -> {targetPos}", piece.GetDisplayName());

        // Анимация движения
        piece.SetPosition(targetWorld, 1.1f);

        // Обновляем ссылки на клетках
        if (prevTile != null && prevTile.currentPiece == piece.gameObject)
            prevTile.currentPiece = null;

        targetTile.currentPiece = piece.gameObject;
        piece.hasMoved = true;

        yield return null;
    }

    /// <summary>
    /// Выполнить атаку
    /// </summary>
    private IEnumerator ExecuteAttack(PieceComponent attacker, Vector2Int targetPos)
    {
        // Проверяем стамину
        if (!TurnManager.Instance.HasEnoughStamina(attacker.GetAttackCost()))
        {
            LoggerManager.Instance?.LogWarning($"Not enough stamina for attack: {attacker.GetDisplayName()}", "AdvancedAI");
            yield break;
        }

        // Находим цель
        var targetTile = BoardManager.Instance.FindTileByPosition(targetPos);
        if (targetTile == null || targetTile.currentPiece == null)
        {
            LoggerManager.Instance?.LogWarning($"No target at position {targetPos}", "AdvancedAI");
            yield break;
        }

        var target = targetTile.currentPiece.GetComponent<PieceComponent>();
        if (target == null || target.team == aiTeam || !target.IsAlive)
        {
            LoggerManager.Instance?.LogWarning($"Invalid target at {targetPos}", "AdvancedAI");
            yield break;
        }

        // Проверяем возможность атаки
        if (!IsTargetInAttackRange(attacker, target))
        {
            LoggerManager.Instance?.LogWarning($"Target not in attack range: {attacker.GetDisplayName()}", "AdvancedAI");
            yield break;
        }

        // Выполняем атаку
        TurnManager.Instance.SpendStamina(attacker.GetAttackCost());

        int prevHP = target.GetCurrentHealth();
        int damage = attacker.GetDamage();
        AttackType atkType = attacker.GetAttackType();

        LoggerManager.Instance?.LogAction($"attack {target.GetDisplayName()} dmg={damage} type={atkType}", attacker.GetDisplayName());

        // Запускаем анимацию атаки
        //attacker.StartAttack(target.gameObject);

        // Ждем немного для анимации
        yield return new WaitForSeconds(0.5f);

        // Применяем урон
        target.TakeDamageOfType(damage, atkType);

        // Пополняем заряд ульты, если был реальный урон
        if (target.GetCurrentHealth() < prevHP)
            attacker?.Ultimates?.AddChargeFromHit();

        if (target.GetCurrentHealth() <= 0)
            LoggerManager.Instance?.LogInfo($"{target.GetDisplayName()} погибает");

        // Обновление UI
        EnemyInfoPanel.Instance?.Refresh();

        attacker.hasMoved = true;
    }

    private bool IsValidPawnAttack(PieceComponent pawn, Vector2Int targetPos)
    {
        if (pawn.data.pieceType != PieceType.Pawn) return true;

        // ИСПОЛЬЗУЕМ ДАННЫЕ ИЗ AttackPatternSO
        if (pawn.data.attackPattern == null)
        {
            LoggerManager.Instance?.LogError($"Пешка {pawn.GetDisplayName()} не имеет AttackPattern!", "PawnValidation");
            return false;
        }

        int range = pawn.data.attackPattern.range;
        bool allowDiagonal = pawn.data.attackPattern.allowDiagonal;
        bool allowStraight = pawn.data.attackPattern.allowStraight;

        Vector2Int delta = targetPos - pawn.boardPosition;
        int manhattanDistance = Mathf.Abs(delta.x) + Mathf.Abs(delta.y);

        // Проверяем по правилам из AttackPatternSO
        bool isValid = false;

        if (allowStraight && !allowDiagonal)
        {
            // Только прямые атаки
            isValid = (delta.x == 0 || delta.y == 0) && manhattanDistance <= range;

            // Для пешек обычно только вперед
            if (isValid)
            {
                int forwardDir = pawn.team == 0 ? 1 : -1;
                bool isForwardOrSide = delta.y == forwardDir || delta.y == 0;
                isValid = isValid && isForwardOrSide;
            }
        }
        else if (!allowStraight && allowDiagonal)
        {
            // Только диагональные атаки (стандартные шахматы)
            isValid = Mathf.Abs(delta.x) == Mathf.Abs(delta.y) &&
                      manhattanDistance <= range * 2 && // Для диагонали
                      Mathf.Abs(delta.x) <= range;

            // Для пешек только вперед по диагонали
            if (isValid)
            {
                int forwardDir = pawn.team == 0 ? 1 : -1;
                isValid = delta.y == forwardDir;
            }
        }
        else if (allowStraight && allowDiagonal)
        {
            // И прямые, и диагональные
            isValid = manhattanDistance <= range;
        }

        if (!isValid)
        {
            LoggerManager.Instance?.LogWarning(
                $"НЕВАЛИДНАЯ АТАКА ПЕШКИ: {pawn.GetDisplayName()} " +
                $"{pawn.boardPosition} -> {targetPos}. " +
                $"Pattern: range={range}, straight={allowStraight}, diagonal={allowDiagonal}",
                "PawnValidation");
        }

        return isValid;
    }

    private bool IsValidKnightAttack(PieceComponent knight, Vector2Int targetPos)
    {
        if (knight.data.pieceType != PieceType.Knight) return true;

        // КОНЬ АТАКУЕТ КАК ПЕШКА (по вашим правилам)

        if (knight.data.attackPattern == null)
        {
            LoggerManager.Instance?.LogError($"Конь {knight.GetDisplayName()} не имеет AttackPattern!", "KnightValidation");
            return false;
        }

        // Используем те же правила, что и для пешки
        return IsValidPawnAttack(knight, targetPos);
    }

    /// <summary>
    /// Проверить, находится ли цель в зоне атаки
    /// </summary>
    private bool IsTargetInAttackRange(PieceComponent pc, PieceComponent target)
    {
        if (pc == null || target == null || pc.data == null) return false;
        if (pc.data.attackPattern == null) return false;

        var board = BoardManager.Instance.board;
        var tiles = pc.data.attackPattern.GetAttackableTiles(pc.boardPosition, board, pc.team);

        if (tiles == null) return false;

        foreach (var t in tiles)
        {
            if (t == null) continue;
            var tc = t.GetComponent<TileComponent>();
            if (tc == null) continue;
            if (tc.boardPosition == target.boardPosition) return true;
        }

        return false;
    }

    /// <summary>
    /// Очистить таблицу транспозиций (можно вызывать между ходами)
    /// </summary>
    public void ClearTranspositionTable()
    {
        minimaxAI?.ClearTranspositionTable();
    }

    /// <summary>
    /// Найти лучший план на несколько ходов вперед
    /// </summary>
    public List<GameMove> FindBestTurnPlan(int maxDepth = 2, int maxActions = 4)
    {
        if (currentState == null)
        {
            Debug.LogError("GameState not captured!");
            return new List<GameMove>();
        }

        LoggerManager.Instance?.LogInfo($"Planning turn with depth {maxDepth}, max actions {maxActions}", "AdvancedAI");

        // Используем улучшенный поиск
        var plan = FindSmartSequence(currentState, aiTeam, maxDepth, maxActions);

        LoggerManager.Instance?.LogInfo($"Best plan found: {plan.Count} actions", "AdvancedAI");

        for (int i = 0; i < plan.Count; i++)
        {
            LoggerManager.Instance?.LogInfo($"  {i + 1}. {plan[i]}", "AdvancedAI");
        }

        return plan;
    }

    /// <summary>
    /// Найти умную последовательность ходов
    /// </summary>
    private List<GameMove> FindSmartSequence(GameState initialState, int team, int maxDepth, int maxActions)
    {
        // Получаем приоритет позиции
        var priority = strategicGoals.EvaluatePositionPriority(initialState, team);
        var recommendations = strategicGoals.GetPositionRecommendations(initialState, team);

        // Логируем рекомендации
        LoggerManager.Instance?.LogInfo("=== СТРАТЕГИЧЕСКИЕ РЕКОМЕНДАЦИИ ===", "Strategy");
        foreach (var rec in recommendations)
        {
            LoggerManager.Instance?.LogInfo($"- {rec}", "Strategy");
        }

        // Адаптируем поиск в зависимости от приоритета
        switch (priority)
        {
            case SimpleStrategicGoals.GoalPriority.VeryHigh:
                // Критическая позиция - ищем спасение или выигрыш
                return FindCriticalSequence(initialState, team, maxActions);

            case SimpleStrategicGoals.GoalPriority.High:
                // Важная позиция - углубленный поиск
                return FindImportantSequence(initialState, team, Mathf.Min(maxDepth + 1, 4), maxActions);

            default:
                // Обычная позиция - стандартный поиск
                return FindStandardSequence(initialState, team, maxDepth, maxActions);
        }
    }

    // В AdvancedAI.cs добавляем:

    /// <summary>
    /// Найти стандартную последовательность ходов (обычная позиция)
    /// </summary>
    private List<GameMove> FindStandardSequence(GameState state, int team, int maxDepth, int maxActions)
    {
        LoggerManager.Instance?.LogInfo("Стандартная позиция - поиск сбалансированного плана", "Strategy");

        var bestSequence = new List<GameMove>();
        float bestScore = float.NegativeInfinity;

        // Генерируем несколько последовательностей и выбираем лучшую
        var candidateSequences = GenerateCandidateSequences(state, team, maxDepth, 5); // 5 кандидатов

        foreach (var sequence in candidateSequences)
        {
            // Симулируем последовательность
            var simulatedState = state.Clone();
            foreach (var move in sequence)
            {
                simulatedState.ApplyMove(move);
            }

            // Оцениваем конечную позицию
            float sequenceScore = evaluator.Evaluate(simulatedState, team);

            // Бонусы за качество последовательности
            sequenceScore += EvaluateSequenceBalance(sequence, state, team);
            sequenceScore += EvaluateTempo(sequence, state, team);

            if (sequenceScore > bestScore)
            {
                bestScore = sequenceScore;
                bestSequence = sequence;
            }
        }

        // Если не нашли хороших последовательностей, используем простой подход
        if (bestSequence.Count == 0 || bestScore < 0)
        {
            bestSequence = FindSimpleBestMoves(state, team, maxActions);
        }

        return bestSequence;
    }

    /// <summary>
    /// Найти важную последовательность (углубленный поиск)
    /// </summary>
    private List<GameMove> FindImportantSequence(GameState state, int team, int maxDepth, int maxActions)
    {
        LoggerManager.Instance?.LogInfo("Важная позиция - углубленный поиск", "Strategy");

        // Используем более глубокий поиск
        var bestSequence = new List<GameMove>();
        float bestScore = float.NegativeInfinity;

        // Генерируем больше кандидатов с большей глубиной
        var candidateSequences = GenerateCandidateSequences(state, team, maxDepth, 8); // 8 кандидатов

        foreach (var sequence in candidateSequences)
        {
            // Симулируем последовательность
            var simulatedState = state.Clone();
            float materialBefore = CalculateMaterial(simulatedState, team);

            foreach (var move in sequence)
            {
                simulatedState.ApplyMove(move);
            }

            // Оцениваем конечную позицию
            float sequenceScore = evaluator.Evaluate(simulatedState, team);

            // Дополнительные критерии для важных позиций
            sequenceScore += EvaluateMaterialChange(materialBefore, simulatedState, team) * 2f;
            sequenceScore += EvaluateKingSafetyChange(sequence, state, simulatedState, team) * 1.5f;
            sequenceScore += EvaluateInitiative(sequence, simulatedState, team);

            if (sequenceScore > bestScore)
            {
                bestScore = sequenceScore;
                bestSequence = sequence;
            }
        }

        // Логируем найденный план
        if (bestSequence.Count > 0)
        {
            LoggerManager.Instance?.LogInfo($"Найден важный план из {bestSequence.Count} ходов, оценка: {bestScore:F1}", "Strategy");
            LogSequenceAnalysis(bestSequence, state, team);
        }

        return bestSequence;
    }

    /// <summary>
    /// Сгенерировать кандидатные последовательности
    /// </summary>
    private List<List<GameMove>> GenerateCandidateSequences(GameState state, int team, int depth, int count)
    {
        var allSequences = new List<List<GameMove>>();

        // Получаем лучшие первые ходы
        var firstMoves = GetBestSingleMoves(state, team, Mathf.Min(count * 2, 10));

        int sequencesGenerated = 0;

        foreach (var firstMove in firstMoves)
        {
            if (sequencesGenerated >= count) break;

            // Симулируем первый ход
            var stateAfterFirst = state.Clone();
            stateAfterFirst.ApplyMove(firstMove);

            // Для глубины 1 - просто возвращаем одиночный ход
            if (depth <= 1)
            {
                allSequences.Add(new List<GameMove> { firstMove });
                sequencesGenerated++;
                continue;
            }

            // Получаем лучшие вторые ходы
            var secondMoves = GetBestSingleMoves(stateAfterFirst, team, 3);

            foreach (var secondMove in secondMoves)
            {
                if (sequencesGenerated >= count) break;

                var sequence = new List<GameMove> { firstMove, secondMove };

                // Для глубины 2+ добавляем третий ход
                if (depth >= 3)
                {
                    var stateAfterSecond = stateAfterFirst.Clone();
                    stateAfterSecond.ApplyMove(secondMove);

                    var thirdMoves = GetBestSingleMoves(stateAfterSecond, team, 2);
                    if (thirdMoves.Count > 0)
                    {
                        sequence.Add(thirdMoves[0]);
                    }
                }

                allSequences.Add(sequence);
                sequencesGenerated++;
            }
        }

        return allSequences;
    }

    /// <summary>
    /// Оценить баланс последовательности (разнообразие фигур, темп)
    /// </summary>
    private float EvaluateSequenceBalance(List<GameMove> sequence, GameState initialState, int team)
    {
        float balanceScore = 0f;

        // Проверяем, какие фигуры используются
        var usedPieces = new HashSet<int>();
        var pieceTypes = new HashSet<PieceType>();

        foreach (var move in sequence)
        {
            var piece = initialState.GetPieceAt(move.From);
            if (piece != null)
            {
                usedPieces.Add(piece.Id);
                pieceTypes.Add(piece.Type);
            }
        }

        // Бонус за использование разных фигур
        balanceScore += usedPieces.Count * 3f;
        balanceScore += (pieceTypes.Count - 1) * 2f; // -1 потому что минимум 1 тип

        // Штраф за использование только пешек в атаке
        if (pieceTypes.Count == 1 && pieceTypes.Contains(PieceType.Pawn))
            balanceScore -= 10f;

        // Бонус за чередование типов ходов (атака/движение)
        int attackCount = sequence.Count(m => m.Type == GameMove.MoveType.Attack);
        int moveCount = sequence.Count(m => m.Type == GameMove.MoveType.Move);

        if (attackCount > 0 && moveCount > 0)
            balanceScore += 5f; // Сбалансированная последовательность

        return balanceScore;
    }

    /// <summary>
    /// Оценить темп (эффективность использования ходов)
    /// </summary>
    private float EvaluateTempo(List<GameMove> sequence, GameState state, int team)
    {
        float tempoScore = 0f;

        // Бонус за каждый полезный ход
        foreach (var move in sequence)
        {
            var piece = state.GetPieceAt(move.From);
            if (piece == null) continue;

            // Ходы фигур с начальных позиций ценятся (развитие)
            if (IsStartingPosition(piece.Position) && !IsStartingPosition(move.To))
                tempoScore += 8f;

            // Атаки ценятся выше
            if (move.Type == GameMove.MoveType.Attack)
                tempoScore += 5f;

            // Движение к вражескому королю
            var enemyKing = FindKing(state, 1 - team);
            if (enemyKing != null)
            {
                float distBefore = Vector2Int.Distance(piece.Position, enemyKing.Position);
                float distAfter = Vector2Int.Distance(move.To, enemyKing.Position);

                if (distAfter < distBefore)
                    tempoScore += (distBefore - distAfter) * 2f;
            }
        }

        // Штраф за слишком много ходов одной фигурой
        var pieceMoveCounts = new Dictionary<int, int>();
        foreach (var move in sequence)
        {
            var piece = state.GetPieceAt(move.From);
            if (piece == null) continue;

            if (!pieceMoveCounts.ContainsKey(piece.Id))
                pieceMoveCounts[piece.Id] = 0;

            pieceMoveCounts[piece.Id]++;

            if (pieceMoveCounts[piece.Id] > 2)
                tempoScore -= 15f; // Штраф за перенапряжение фигуры
        }

        return tempoScore;
    }

    /// <summary>
    /// Оценить изменение материального баланса
    /// </summary>
    private float EvaluateMaterialChange(float materialBefore, GameState stateAfter, int team)
    {
        float materialAfter = CalculateMaterial(stateAfter, team);
        return materialAfter - materialBefore;
    }

    /// <summary>
    /// Оценить изменение безопасности короля
    /// </summary>
    private float EvaluateKingSafetyChange(List<GameMove> sequence, GameState stateBefore, GameState stateAfter, int team)
    {
        float safetyBefore = EvaluateKingSafety(stateBefore, team);
        float safetyAfter = EvaluateKingSafety(stateAfter, team);

        return safetyAfter - safetyBefore; // Положительно = безопаснее
    }

    /// <summary>
    /// Оценить безопасность короля
    /// </summary>
    private float EvaluateKingSafety(GameState state, int team)
    {
        var king = FindKing(state, team);
        if (king == null) return 0f;

        float safety = 100f;

        // Штраф за вражеские фигуры рядом
        var enemies = state.GetOpponentPieces(team);
        int enemiesNearKing = 0;

        foreach (var enemy in enemies)
        {
            float dist = Vector2Int.Distance(king.Position, enemy.Position);
            if (dist <= 2f)
                enemiesNearKing++;
        }

        safety -= enemiesNearKing * 20f;

        // Бонус за свои фигуры вокруг короля
        var allies = state.GetPiecesForTeam(team);
        int alliesNearKing = 0;

        foreach (var ally in allies)
        {
            if (ally.Type == PieceType.King) continue;

            float dist = Vector2Int.Distance(king.Position, ally.Position);
            if (dist <= 2f)
                alliesNearKing++;
        }

        safety += alliesNearKing * 10f;

        return safety;
    }

    /// <summary>
    /// Оценить инициативу (кто атакует)
    /// </summary>
    private float EvaluateInitiative(List<GameMove> sequence, GameState finalState, int team)
    {
        float initiative = 0f;

        // Считаем атаки в последовательности
        int attacksInSequence = sequence.Count(m => m.Type == GameMove.MoveType.Attack);
        initiative += attacksInSequence * 8f;

        // Оцениваем угрозы в конечной позиции
        var myPieces = finalState.GetPiecesForTeam(team);
        var enemyPieces = finalState.GetOpponentPieces(team);

        // Сколько вражеских фигур мы атакуем
        foreach (var myPiece in myPieces)
        {
            var attackPositions = MoveGenerator.GenerateAttackPositions(finalState, myPiece);
            foreach (var enemy in enemyPieces)
            {
                if (attackPositions.Contains(enemy.Position))
                    initiative += 5f;
            }
        }

        // Сколько наших фигур атакует враг (отрицательно)
        foreach (var enemy in enemyPieces)
        {
            var attackPositions = MoveGenerator.GenerateAttackPositions(finalState, enemy);
            foreach (var myPiece in myPieces)
            {
                if (attackPositions.Contains(myPiece.Position))
                    initiative -= 3f;
            }
        }

        return initiative;
    }

    /// <summary>
    /// Рассчитать материальный баланс
    /// </summary>
    private float CalculateMaterial(GameState state, int team)
    {
        float material = 0f;

        foreach (var piece in state.GetPiecesForTeam(team))
        {
            material += GetPieceValue(piece);
        }

        return material;
    }

    /// <summary>
    /// Проанализировать и залогировать последовательность
    /// </summary>
    private void LogSequenceAnalysis(List<GameMove> sequence, GameState initialState, int team)
    {
        LoggerManager.Instance?.LogInfo("=== АНАЛИЗ ПОСЛЕДОВАТЕЛЬНОСТИ ===", "Strategy");

        var simulatedState = initialState.Clone();

        for (int i = 0; i < sequence.Count; i++)
        {
            var move = sequence[i];
            var piece = simulatedState.GetPieceAt(move.From);
            var target = simulatedState.GetPieceAt(move.To);

            string analysis = $"Ход {i + 1}: ";

            if (piece != null)
                analysis += $"{piece.Type} ";

            if (move.Type == GameMove.MoveType.Attack)
            {
                analysis += $"атакует ";
                if (target != null)
                    analysis += $"{target.Type} ";

                // Оценка атаки
                if (target?.Type == PieceType.King)
                    analysis += "(КРИТИЧЕСКАЯ АТАКА!)";
                else if (target != null && piece != null && target.Health <= piece.Damage)
                    analysis += "(добивание)";
            }
            else
            {
                analysis += $"двигается ";

                // Анализ цели движения
                var enemyKing = FindKing(simulatedState, 1 - team);
                if (enemyKing != null && piece != null)
                {
                    float newDist = Vector2Int.Distance(move.To, enemyKing.Position);
                    float oldDist = Vector2Int.Distance(piece.Position, enemyKing.Position);

                    if (newDist < oldDist)
                        analysis += $"(приближается к королю: {oldDist:F1} → {newDist:F1})";
                }

                if (IsCenterSquare(move.To))
                    analysis += "(контроль центра)";
            }

            LoggerManager.Instance?.LogInfo(analysis, "Strategy");
            simulatedState.ApplyMove(move);
        }

        // Оценка итоговой позиции
        float finalScore = evaluator.Evaluate(simulatedState, team);
        LoggerManager.Instance?.LogInfo($"Итоговая оценка позиции: {finalScore:F1}", "Strategy");
    }

    private List<GameMove> FindCriticalSequence(GameState state, int team, int maxActions)
    {
        LoggerManager.Instance?.LogInfo("КРИТИЧЕСКАЯ ПОЗИЦИЯ! Ищем спасение/выигрыш", "Strategy");

        // Ищем ходы, которые меняют ситуацию
        var criticalMoves = new List<GameMove>();
        var allMoves = MoveGenerator.GetLegalMoves(state, team);

        foreach (var move in allMoves)
        {
            // Симулируем ход
            var newState = state.Clone();
            newState.ApplyMove(move);

            // Проверяем, уходит ли король из-под шаха
            if (MoveGenerator.IsKingInCheck(state, team) && !MoveGenerator.IsKingInCheck(newState, team))
            {
                criticalMoves.Add(move);
                continue;
            }

            // Проверяем, создаем ли мы матовую угрозу
            if (MoveGenerator.IsKingInCheck(newState, 1 - team))
            {
                // Проверяем, мат ли это
                var nextState = newState.Clone();
                nextState.CurrentTeam = 1 - team; // Передаем ход противнику
                if (MoveGenerator.IsCheckmate(nextState, 1 - team))
                {
                    LoggerManager.Instance?.LogInfo($"Найден мат в 1 ход: {move}", "Strategy");
                    return new List<GameMove> { move };
                }
                else
                {
                    criticalMoves.Add(move);
                }
            }
        }

        // Если нашли критические ходы, возвращаем лучший
        if (criticalMoves.Count > 0)
        {
            // Оцениваем критические ходы
            var bestCritical = GetBestSingleMoves(state, team, 1).FirstOrDefault();
            if (!bestCritical.Equals(default(GameMove)))
                return new List<GameMove> { bestCritical };
        }

        // Если не нашли критических ходов, используем стандартный поиск
        return FindStandardSequence(state, team, 3, maxActions);
    }

    /// <summary>
    /// Сгенерировать перспективные последовательности ходов
    /// </summary>
    private List<List<GameMove>> GeneratePromisingSequences(GameState state, int team, int sequenceLength, int numSequences)
    {
        var allSequences = new List<List<GameMove>>();

        // Получаем лучшие одиночные ходы
        var bestSingleMoves = GetBestSingleMoves(state, team, 5);

        // Для каждого хорошего первого хода строим продолжение
        foreach (var firstMove in bestSingleMoves)
        {
            // Симулируем первый ход
            var stateAfterFirst = state.Clone();
            stateAfterFirst.ApplyMove(firstMove);

            // Ищем хорошие вторые ходы
            var secondMoves = GetBestSingleMoves(stateAfterFirst, team, 3);

            foreach (var secondMove in secondMoves)
            {
                var sequence = new List<GameMove> { firstMove, secondMove };

                // Если нужна более длинная последовательность
                if (sequenceLength > 2)
                {
                    var stateAfterSecond = stateAfterFirst.Clone();
                    stateAfterSecond.ApplyMove(secondMove);

                    var thirdMoves = GetBestSingleMoves(stateAfterSecond, team, 2);
                    if (thirdMoves.Count > 0)
                    {
                        sequence.Add(thirdMoves[0]);
                    }
                }

                allSequences.Add(sequence);

                // Ограничиваем количество
                if (allSequences.Count >= numSequences)
                    break;
            }

            if (allSequences.Count >= numSequences)
                break;
        }

        return allSequences;
    }

    /// <summary>
    /// Получить лучшие одиночные ходы
    /// </summary>
    private List<GameMove> GetBestSingleMoves(GameState state, int team, int count)
    {
        var moves = MoveGenerator.GetLegalMoves(state, team);
        var scoredMoves = new List<(GameMove move, float score)>();

        foreach (var move in moves)
        {
            float score = EvaluateMoveWithHistory(move, state, team);
            scoredMoves.Add((move, score));
        }

        // Сортировка по убыванию
        scoredMoves.Sort((a, b) => b.score.CompareTo(a.score));

        return scoredMoves.Take(count).Select(x => x.move).ToList();
    }

    // Добавляем метод для сброса истории в начале хода:
    public void ResetHistoryForNewTurn()
    {
        moveHistory.ResetForNewTurn();
    }

    /// <summary>
    /// Оценить качество последовательности ходов
    /// </summary>
    private float EvaluateSequenceQuality(List<GameMove> sequence, GameState initialState, int team)
    {
        float quality = 0f;

        // Бонус за согласованность ходов (одна фигура делает несколько полезных ходов)
        var pieceIds = new HashSet<int>();
        foreach (var move in sequence)
        {
            var piece = initialState.GetPieceAt(move.From);
            if (piece != null)
            {
                if (pieceIds.Contains(piece.Id))
                    quality += 5f; // Бонус за использование той же фигуры
                else
                    pieceIds.Add(piece.Id);
            }
        }

        // Бонус за разнообразие (разные фигуры)
        if (pieceIds.Count > 1)
            quality += 3f;

        // Бонус за короткие эффективные последовательности
        quality += (10f / sequence.Count); // Чем короче, тем лучше

        return quality;
    }

    /// <summary>
    /// Найти простые лучшие ходы (fallback)
    /// </summary>
    private List<GameMove> FindSimpleBestMoves(GameState state, int team, int maxActions)
    {
        var plan = new List<GameMove>();
        var simulatedState = state.Clone();

        for (int i = 0; i < maxActions; i++)
        {
            if (simulatedState.TeamStamina[team] <= 0)
                break;

            var bestMove = GetBestSingleMoves(simulatedState, team, 1).FirstOrDefault();
            if (bestMove.Equals(default(GameMove)))
                break;

            plan.Add(bestMove);
            simulatedState.ApplyMove(bestMove);
        }

        return plan;
    }

    /// <summary>
    /// Рекурсивный поиск лучшей последовательности ходов
    /// </summary>
    private (List<GameMove> Sequence, float Score) FindBestSequenceRecursive(
        GameState state, int depthRemaining, int maxActions, int team, List<GameMove> currentSequence)
    {
        // Базовые условия
        if (depthRemaining <= 0 || currentSequence.Count >= maxActions || state.IsGameOver)
        {
            // Оцениваем конечное состояние
            float score = evaluator.Evaluate(state, team);
            return (new List<GameMove>(currentSequence), score);
        }

        // Получаем все возможные ходы
        var legalMoves = MoveGenerator.GetLegalMoves(state, team);
        if (legalMoves.Count == 0)
        {
            float score = evaluator.Evaluate(state, team);
            return (new List<GameMove>(currentSequence), score);
        }

        List<GameMove> bestSequence = new List<GameMove>();
        float bestScore = float.NegativeInfinity;

        // Сортируем ходы для лучшей производительности (самые перспективные первые)
        var orderedMoves = OrderMovesForPlanning(legalMoves, state, team);

        // Ограничиваем количество рассматриваемых ходов для производительности
        int movesToConsider = Mathf.Min(orderedMoves.Count, depthRemaining * 3);

        for (int i = 0; i < movesToConsider; i++)
        {
            var move = orderedMoves[i];

            // Клонируем состояние и применяем ход
            var newState = state.Clone();
            newState.ApplyMove(move);

            // Добавляем ход в текущую последовательность
            currentSequence.Add(move);

            // Рекурсивно ищем дальше (уменьшаем глубину)
            var result = FindBestSequenceRecursive(
                newState,
                depthRemaining - 1,
                maxActions,
                team,
                currentSequence
            );

            // Удаляем ход из последовательности для следующей итерации
            currentSequence.RemoveAt(currentSequence.Count - 1);

            // Учитываем длину последовательности в оценке (длиннее = лучше)
            float adjustedScore = result.Score + (result.Sequence.Count * 0.1f);

            if (adjustedScore > bestScore)
            {
                bestScore = adjustedScore;
                bestSequence = new List<GameMove> { move };
                bestSequence.AddRange(result.Sequence);

                // Ограничиваем длину последовательности
                if (bestSequence.Count > maxActions)
                {
                    bestSequence = bestSequence.Take(maxActions).ToList();
                }
            }

            // Альфа-отсечение (если последовательность уже достаточно хороша)
            if (bestScore > 1000f) // Если нашли выигрышную комбинацию
                break;
        }

        return (bestSequence, bestScore);
    }

    /// <summary>
    /// Сортировка ходов для планирования
    /// </summary>
    private List<GameMove> OrderMovesForPlanning(List<GameMove> moves, GameState state, int team)
    {
        var scoredMoves = new List<(GameMove move, float score)>();

        foreach (var move in moves)
        {
            float score = 0f;

            var piece = state.GetPieceAt(move.From);
            var target = state.GetPieceAt(move.To);

            if (piece != null)
            {
                // Атаки ценятся выше
                if (move.Type == GameMove.MoveType.Attack && target != null)
                {
                    // MVV-LVA
                    float attackerValue = GetPieceValue(piece);
                    float targetValue = GetPieceValue(target);
                    score += (targetValue * 10f) - (attackerValue * 0.1f);

                    // Бонус за атаку короля
                    if (target.Type == PieceType.King)
                        score += 500f;

                    // Бонус за добивание
                    if (target.Health <= piece.Damage)
                        score += targetValue * 0.5f;
                }

                // Движение к врагам
                if (move.Type == GameMove.MoveType.Move)
                {
                    // Находим ближайшего врага
                    float minDist = float.MaxValue;
                    foreach (var enemy in state.GetOpponentPieces(team))
                    {
                        float dist = Vector2Int.Distance(move.To, enemy.Position);
                        if (dist < minDist) minDist = dist;
                    }

                    if (minDist < float.MaxValue)
                    {
                        score += (10f - minDist) * 2f;
                    }
                }
            }

            scoredMoves.Add((move, score));
        }

        // Сортировка по убыванию оценки
        return scoredMoves
            .OrderByDescending(x => x.score)
            .Select(x => x.move)
            .ToList();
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

    /// <summary>
    /// Найти быстрый хороший ход (для дополнительных действий)
    /// </summary>
    public GameMove FindQuickMove()
    {
        if (currentState == null) return default;

        // Быстрый поиск с малой глубиной
        var tempMinimax = new MinimaxAI(
            evaluator: evaluator,
            depth: 2, // Малая глубина для скорости
            iterativeDeepening: false,
            timeLimitMs: 500f, // Короткий лимит
            useTT: false
        );

        var searchInfo = tempMinimax.FindBestMove(currentState, aiTeam);
        return searchInfo?.BestMove ?? default;
    }

    // Также обновляем CaptureCurrentState для лучшей производительности:
    public void CaptureCurrentState()
    {
        currentState = GameState.CaptureCurrentState();
        LoggerManager.Instance?.LogInfo($"GameState captured. Team {aiTeam} turn, stamina: {currentState.TeamStamina[aiTeam]}", "AdvancedAI");
    }
}