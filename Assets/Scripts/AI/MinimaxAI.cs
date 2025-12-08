using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

/// <summary>
/// Алгоритм Minimax с альфа-бета отсечением для поиска лучшего хода
/// </summary>
public class MinimaxAI
{
    private PositionEvaluator evaluator;
    private int maxDepth;
    private bool useIterativeDeepening;
    private float timeLimit; // в миллисекундах
    private bool useTranspositionTable;
    private MoveHistory moveHistory;

    // Для статистики и логирования
    private int nodesEvaluated;
    private int quiescenceNodes;
    private int alphaBetaCutoffs;
    private int transpositionHits;
    private Stopwatch searchTimer;

    // MinimaxAI.cs — поля класса (вверху)
    private const float KING_CHECK_PENALTY = 20000f;
    private const float ATTACK_ON_KING_PENALTY = 4000f;

    private float UNDO_MOVE_PENALTY = 200f;
    private float REPEAT_MOVE_PENALTY = 150f;

    // Таблица транспозиций для оптимизации
    private Dictionary<ulong, TranspositionEntry> transpositionTable;

    /// <summary>
    /// Информация о поиске для анализа
    /// </summary>
    public class SearchInfo
    {
        public GameMove BestMove;
        public float BestScore;
        public int DepthReached;
        public int NodesVisited;
        public int QuiescenceNodes;
        public int AlphaBetaCutoffs;
        public int TranspositionHits;
        public float SearchTime;
        public List<string> SearchLog = new List<string>();

        public override string ToString()
        {
            return $"Move: {BestMove}, Score: {BestScore:F2}, Depth: {DepthReached}, " +
                   $"Time: {SearchTime:F0}ms, Nodes: {NodesVisited}, " +
                   $"Cutoffs: {AlphaBetaCutoffs}, TT Hits: {TranspositionHits}";
        }
    }

    public SearchInfo LastSearchInfo { get; private set; }  // exposes last finished search info

    /// <summary>
    /// Запись в таблице транспозиций
    /// </summary>
    private struct TranspositionEntry
    {
        public ulong ZobristKey;
        public int Depth;
        public float Value;
        public TranspositionFlag Flag;
        public GameMove BestMove;
    }

    private enum TranspositionFlag
    {
        Exact,
        LowerBound,
        UpperBound
    }

    /// <summary>
    /// Конструктор Minimax AI
    /// </summary>
    /// <param name="evaluator">Оценочная функция</param>
    /// <param name="depth">Максимальная глубина поиска</param>
    /// <param name="iterativeDeepening">Использовать итеративное углубление</param>
    /// <param name="timeLimitMs">Лимит времени в миллисекундах</param>
    /// <param name="useTT">Использовать таблицу транспозиций</param>
    public MinimaxAI(PositionEvaluator evaluator, int depth = 3,
                bool iterativeDeepening = true, float timeLimitMs = 2000f,
                bool useTT = true, MoveHistory history = null)
    {
        this.evaluator = evaluator;
        this.maxDepth = depth;
        this.useIterativeDeepening = iterativeDeepening;
        this.timeLimit = timeLimitMs;
        this.useTranspositionTable = useTT;
        this.moveHistory = history;

        if (useTT)
        {
            transpositionTable = new Dictionary<ulong, TranspositionEntry>();
        }
    }

    /// <summary>
    /// Найти лучший ход для указанной команды
    /// </summary>
    public SearchInfo FindBestMove(GameState initialState, int team)
    {
        var searchInfo = new SearchInfo();
        searchTimer = Stopwatch.StartNew();

        ResetStatistics();

        // Генерируем все возможные ходы
        var legalMoves = MoveGenerator.GenerateAllMoves(initialState, team);

        if (legalMoves.Count == 0)
        {
            searchInfo.BestMove = default;
            searchInfo.BestScore = float.NegativeInfinity;
            searchInfo.SearchTime = searchTimer.ElapsedMilliseconds;
            return searchInfo;
        }

        GameMove bestMove = legalMoves[0];
        float bestScore = float.NegativeInfinity;

        if (useIterativeDeepening)
        {
            // Итеративное углубление
            searchInfo.SearchLog.Add($"Starting iterative deepening (time limit: {timeLimit}ms)");

            for (int currentDepth = 1; currentDepth <= maxDepth; currentDepth++)
            {
                if (searchTimer.ElapsedMilliseconds > timeLimit * 0.8f)
                {
                    searchInfo.SearchLog.Add($"Time limit reached at depth {currentDepth - 1}");
                    break;
                }

                float alpha = float.NegativeInfinity;
                float beta = float.PositiveInfinity;

                GameMove depthBestMove = bestMove; // Начинаем с лучшего хода предыдущей глубины
                float depthBestScore = float.NegativeInfinity;

                // Сортировка ходов для лучшего отсечения (MVV-LVA)
                var sortedMoves = OrderMoves(legalMoves, initialState, team, depthBestMove);

                foreach (var move in sortedMoves)
                {
                    // Симулируем ход
                    var newState = initialState.Clone();
                    newState.ApplyMove(move);

                    // Рекурсивный вызов Minimax
                    float score = -Minimax(newState, currentDepth - 1, -beta, -alpha, false, team);

                    // Обновляем лучший ход
                    if (score > depthBestScore || (Mathf.Approximately(score, depthBestScore) && Random.value > 0.5f))
                    {
                        depthBestScore = score;
                        depthBestMove = move;
                    }

                    alpha = Mathf.Max(alpha, depthBestScore);

                    // Проверка времени
                    if (searchTimer.ElapsedMilliseconds > timeLimit)
                    {
                        searchInfo.SearchLog.Add($"Time out during move evaluation at depth {currentDepth}");
                        break;
                    }
                }

                bestMove = depthBestMove;
                bestScore = depthBestScore;
                searchInfo.DepthReached = currentDepth;

                searchInfo.SearchLog.Add($"Depth {currentDepth}: Best move {bestMove}, Score {bestScore:F2}, " +
                                       $"Nodes {nodesEvaluated}, Time {searchTimer.ElapsedMilliseconds}ms");

                // Если найдена победа, можно остановиться раньше
                if (bestScore > 90000f) // Мат в 1 ход
                {
                    searchInfo.SearchLog.Add($"Found forced mate, stopping search");
                    break;
                }

                // Очищаем таблицу транспозиций между глубинами для свежего поиска
                if (useTranspositionTable)
                {
                    transpositionTable.Clear();
                }
            }
        }
        else
        {
            // Поиск на фиксированную глубину
            searchInfo.SearchLog.Add($"Starting fixed-depth search (depth: {maxDepth})");

            float alpha = float.NegativeInfinity;
            float beta = float.PositiveInfinity;

            var sortedMoves = OrderMoves(legalMoves, initialState, team, default);

            foreach (var move in sortedMoves)
            {
                var newState = initialState.Clone();
                newState.ApplyMove(move);

                float score = -Minimax(newState, maxDepth - 1, -beta, -alpha, false, team);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMove = move;
                }

                alpha = Mathf.Max(alpha, bestScore);

                if (searchTimer.ElapsedMilliseconds > timeLimit)
                {
                    searchInfo.SearchLog.Add($"Time out during move evaluation");
                    break;
                }
            }

            searchInfo.DepthReached = maxDepth;
        }

        searchTimer.Stop();

        // Заполняем информацию о поиске
        searchInfo.BestMove = bestMove;
        searchInfo.BestScore = bestScore;
        searchInfo.NodesVisited = nodesEvaluated;
        searchInfo.QuiescenceNodes = quiescenceNodes;
        searchInfo.AlphaBetaCutoffs = alphaBetaCutoffs;
        searchInfo.TranspositionHits = transpositionHits;
        searchInfo.SearchTime = searchTimer.ElapsedMilliseconds;

        return searchInfo;
    }

    /// <summary>
    /// Рекурсивный алгоритм Minimax с альфа-бета отсечением
    /// </summary>
    private float Minimax(GameState state, int depth, float alpha, float beta,
                         bool maximizing, int rootTeam)
    {
        nodesEvaluated++;

        // Проверка терминального состояния
        if (state.IsGameOver || depth == 0)
        {
            // Если игра окончена, оцениваем терминальное состояние
            if (state.IsGameOver)
            {
                if (state.WinningTeam == rootTeam)
                    return 100000f - depth; // Выигрыш, чем раньше - тем лучше
                else if (state.WinningTeam == (1 - rootTeam))
                    return -100000f + depth; // Проигрыш, чем позже - тем лучше
                else
                    return 0f; // Ничья
            }

            // Квиешенс-поиск для статической оценки в тактических позициях
            return QuiescenceSearch(state, alpha, beta, rootTeam, 3);
        }

        // Проверка таблицы транспозиций
        ulong zobristKey = CalculateZobristKey(state);
        if (useTranspositionTable && transpositionTable.TryGetValue(zobristKey, out var ttEntry))
        {
            if (ttEntry.Depth >= depth)
            {
                transpositionHits++;

                switch (ttEntry.Flag)
                {
                    case TranspositionFlag.Exact:
                        return ttEntry.Value;
                    case TranspositionFlag.LowerBound:
                        if (ttEntry.Value >= beta) return ttEntry.Value;
                        break;
                    case TranspositionFlag.UpperBound:
                        if (ttEntry.Value <= alpha) return ttEntry.Value;
                        break;
                }
            }
        }

        float bestValue = maximizing ? float.NegativeInfinity : float.PositiveInfinity;
        GameMove ttBestMove = default;
        TranspositionFlag ttFlag = TranspositionFlag.Exact;

        // Генерация и сортировка ходов
        var moves = MoveGenerator.GenerateAllMoves(state, state.CurrentTeam);
        var orderedMoves = OrderMoves(moves, state, state.CurrentTeam, default);

        foreach (var move in orderedMoves)
        {
            var newState = state.Clone();
            newState.ApplyMove(move);

            float value;

            if (maximizing)
            {
                value = Minimax(newState, depth - 1, alpha, beta, false, rootTeam);
                if (value > bestValue)
                {
                    bestValue = value;
                    ttBestMove = move;
                }
                alpha = Mathf.Max(alpha, bestValue);
            }
            else
            {
                value = Minimax(newState, depth - 1, alpha, beta, true, rootTeam);
                if (value < bestValue)
                {
                    bestValue = value;
                    ttBestMove = move;
                }
                beta = Mathf.Min(beta, bestValue);
            }

            // Альфа-бета отсечение
            if (beta <= alpha)
            {
                alphaBetaCutoffs++;
                ttFlag = maximizing ? TranspositionFlag.LowerBound : TranspositionFlag.UpperBound;
                break;
            }

            // Проверка времени (для корневой функции)
            if (searchTimer.ElapsedMilliseconds > timeLimit)
                break;
        }

        // Сохранение в таблицу транспозиций
        if (useTranspositionTable)
        {
            var newEntry = new TranspositionEntry
            {
                ZobristKey = zobristKey,
                Depth = depth,
                Value = bestValue,
                Flag = ttFlag,
                BestMove = ttBestMove
            };

            transpositionTable[zobristKey] = newEntry;
        }

        return bestValue;
    }

    /// <summary>
    /// Квиешенс-поиск для статической оценки в тактических позициях
    /// </summary>
    private float QuiescenceSearch(GameState state, float alpha, float beta,
                                  int rootTeam, int qDepth)
    {
        quiescenceNodes++;

        // Статическая оценка позиции
        float standPat = evaluator.Evaluate(state, rootTeam);

        if (qDepth <= 0)
            return standPat;

        // Если статическая оценка уже достаточно хороша/плоха
        if (standPat >= beta)
            return beta;
        if (standPat > alpha)
            alpha = standPat;

        // Генерируем только тактические ходы (атаки)
        var tacticalMoves = new List<GameMove>();
        var allMoves = MoveGenerator.GenerateAllMoves(state, state.CurrentTeam);

        foreach (var move in allMoves)
        {
            if (move.Type == GameMove.MoveType.Attack)
            {
                tacticalMoves.Add(move);
            }
        }

        // Если нет тактических ходов, возвращаем статическую оценку
        if (tacticalMoves.Count == 0)
            return standPat;

        // Сортировка атак (самые выгодные первыми)
        tacticalMoves.Sort((a, b) =>
        {
            var pieceA = state.GetPieceAt(a.From);
            var pieceB = state.GetPieceAt(b.From);
            var targetA = state.GetPieceAt(a.To);
            var targetB = state.GetPieceAt(b.To);

            if (pieceA == null || pieceB == null || targetA == null || targetB == null)
                return 0;

            // MVV-LVA: Most Valuable Victim - Least Valuable Aggressor
            float scoreA = GetPieceValue(targetA) - GetPieceValue(pieceA) * 0.1f;
            float scoreB = GetPieceValue(targetB) - GetPieceValue(pieceB) * 0.1f;

            return scoreB.CompareTo(scoreA);
        });

        foreach (var move in tacticalMoves)
        {
            var newState = state.Clone();
            newState.ApplyMove(move);

            float score = -QuiescenceSearch(newState, -beta, -alpha, rootTeam, qDepth - 1);

            if (score >= beta)
                return beta;
            if (score > alpha)
                alpha = score;
        }

        return alpha;
    }

    /// <summary>
    /// Сортировка ходов для лучшего отсечения
    /// </summary>
    private List<GameMove> OrderMoves(List<GameMove> moves, GameState state,
                                     int team, GameMove previousBestMove)
    {
        var scoredMoves = new List<(GameMove move, float score)>();
        float baseEval = evaluator.Evaluate(state, team);

        foreach (var move in moves)
        {
            float score = 0f;

            // 1. Предыдущий лучший ход идет первым
            if (move.Equals(previousBestMove))
                score += 10000f;

            // 2. Ходы из таблицы транспозиций
            if (useTranspositionTable)
            {
                ulong key = CalculateZobristKey(state);
                if (transpositionTable.TryGetValue(key, out var entry))
                {
                    if (entry.BestMove.Equals(move))
                        score += 5000f;
                }
            }

            // 3. Тактические ходы (атаки) ценятся выше
            if (move.Type == GameMove.MoveType.Attack)
            {
                var attacker = state.GetPieceAt(move.From);
                var target = state.GetPieceAt(move.To);

                if (attacker != null && target != null)
                {
                    // MVV-LVA (Most Valuable Victim - Least Valuable Aggressor)
                    float attackerValue = GetPieceValue(attacker);
                    float targetValue = GetPieceValue(target);

                    score += (targetValue * 10f) - (attackerValue * 0.1f);

                    // Дополнительный бонус за шах
                    if (target.Type == PieceType.King)
                        score += 500f;
                }
            }

            // 4. Ходы королем в эндшпиле
            var piece = state.GetPieceAt(move.From);
            if (piece != null && piece.Type == PieceType.King)
            {
                // В эндшпиле король должен идти в центр
                float centerDistance = Vector2Int.Distance(move.To, new Vector2Int(3, 3));
                score += 50f - centerDistance * 10f;
            }

            // Симулируем ход на копии состояния (Clone + ApplyMove)
            var simState = state.Clone();
            simState.ApplyMove(move);

            // cheapScore (дельта оценки)
            float cheapDelta = evaluator.Evaluate(simState, team) - baseEval;
            score += cheapDelta; // относительная прибавка/штраф

            // history penalty (если доступна история)
            if (moveHistory != null)
            {
                float historyPenalty = moveHistory.GetUselessMovePenalty(move.PieceId, move.To);
                score += historyPenalty;
                if (moveHistory.WasRecentlyAtPosition(move.PieceId, move.To))
                    score -= UNDO_MOVE_PENALTY;
            }

            //int lookback = 2; // проверяем последние 4 хода
            //if (moveHistory != null)
            //{
            //    int countSame = 0;
            //    for (int i = moveHistory.Count - 1; i >= 0 && i >= moveHistory.Count - lookback; --i)
            //    {
            //        var h = moveHistory[i];
            //        if (h.From == move.From && h.To == move.To) countSame++;
            //    }
            //    if (countSame > 0)
            //    {
            //        score -= REPEAT_MOVE_PENALTY * countSame;
            //    }
            //}

            // 3) king-safety penalty
            if (MoveGenerator.IsKingInCheck(simState, team))
            {
                // Если после хода наш король под шахом — строгий штраф
                score -= KING_CHECK_PENALTY;
            }
            else
            {
                var kingBefore = FindKingPosition(state, team);
                var kingAfter = FindKingPosition(simState, team);
                if (kingBefore.HasValue && kingAfter.HasValue && kingBefore.Value == kingAfter.Value)
                {
                    int beforeEnemies = CountEnemyPiecesNear(state, kingBefore.Value, team, 2);
                    int afterEnemies = CountEnemyPiecesNear(simState, kingAfter.Value, team, 2);
                    int diff = afterEnemies - beforeEnemies;
                    if (diff > 0)
                        score -= diff * ATTACK_ON_KING_PENALTY;
                }
            }

            // 5. Ходы, которые улучшают позицию
            // (упрощенная эвристика - можно улучшить)
            score += Random.Range(-10f, 10f); // Немного случайности для разнообразия

            scoredMoves.Add((move, score));
        }

        // Сортировка по убыванию оценки
        scoredMoves.Sort((a, b) => b.score.CompareTo(a.score));

        var result = new List<GameMove>();
        foreach (var item in scoredMoves)
        {
            result.Add(item.move);
        }

        return result;
    }

    private Vector2Int? FindKingPosition(GameState s, int team)
    {
        foreach (var p in s.GetPiecesForTeam(team))
            if (p.Type == PieceType.King) return p.Position;
        return null;
    }

    private int CountEnemyPiecesNear(GameState s, Vector2Int pos, int team, int radius)
    {
        int cnt = 0;
        foreach (var enemy in s.GetOpponentPieces(team))
        {
            if (!enemy.IsAlive) continue;
            float d = Vector2Int.Distance(pos, enemy.Position);
            if (d <= radius) cnt++;
        }
        return cnt;
    }

    /// <summary>
    /// Вычислить ключ Зобриста для позиции (упрощенная версия)
    /// </summary>
    private ulong CalculateZobristKey(GameState state)
    {
        ulong key = 0;

        // Хэш фигур на доске
        for (int x = 0; x < GameState.BOARD_SIZE; x++)
        {
            for (int y = 0; y < GameState.BOARD_SIZE; y++)
            {
                var piece = state.GetPieceAt(new Vector2Int(x, y));
                if (piece != null)
                {
                    // Простой хэш на основе позиции, типа и команды
                    ulong pieceHash = (ulong)((x << 8) | (y << 4) | ((int)piece.Type << 2) | piece.Team);
                    key ^= pieceHash;
                }
            }
        }

        // Добавляем текущую команду
        key ^= (ulong)state.CurrentTeam;

        return key;
    }

    /// <summary>
    /// Получить базовую ценность фигуры
    /// </summary>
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
    /// Сброс статистики
    /// </summary>
    private void ResetStatistics()
    {
        nodesEvaluated = 0;
        quiescenceNodes = 0;
        alphaBetaCutoffs = 0;
        transpositionHits = 0;

        if (useTranspositionTable)
        {
            transpositionTable.Clear();
        }
    }

    /// <summary>
    /// Очистить таблицу транспозиций
    /// </summary>
    public void ClearTranspositionTable()
    {
        if (transpositionTable != null)
            transpositionTable.Clear();
    }
}