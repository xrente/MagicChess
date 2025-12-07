using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Оценочная функция позиции для Minimax
/// </summary>
public class PositionEvaluator
{
    private EvaluationWeights weights;

    public PositionEvaluator(EvaluationWeights weights)
    {
        this.weights = weights;
    }

    /// <summary>
    /// Оценить позицию для указанной команды
    /// Положительное значение = преимущество команды
    /// </summary>
    public float Evaluate(GameState state, int team)
    {
        if (state.IsGameOver)
        {
            return EvaluateTerminalState(state, team);
        }

        float totalScore = 0f;

        // 1. Материальный баланс
        totalScore += EvaluateMaterial(state, team);

        // 2. Позиционные факторы
        totalScore += EvaluatePositional(state, team);

        // 3. Мобильность и контроль
        totalScore += EvaluateMobility(state, team);

        // 4. Здоровье и ресурсы
        totalScore += EvaluateResources(state, team);

        // 5. Тактические факторы
        totalScore += EvaluateTactical(state, team);

        // 6. Коррекция по фазе игры
        float gamePhase = CalculateGamePhase(state);
        totalScore *= (1f + weights.GamePhaseInfluence * gamePhase);

        return totalScore;
    }

    /// <summary>
    /// Оценка терминального состояния (мат/пат)
    /// </summary>
    private float EvaluateTerminalState(GameState state, int team)
    {
        if (state.WinningTeam.HasValue)
        {
            // Кто-то победил
            if (state.WinningTeam.Value == team)
                return 100000f; // Мы победили
            else
                return -100000f; // Мы проиграли
        }

        // Пат или ничья
        return 0f;
    }

    /// <summary>
    /// Материальный баланс
    /// </summary>
    private float EvaluateMaterial(GameState state, int team)
    {
        float materialScore = 0f;

        foreach (var piece in state.AllPieces)
        {
            if (!piece.IsAlive) continue;

            float pieceValue = GetPieceValue(piece);

            if (piece.Team == team)
                materialScore += pieceValue;
            else
                materialScore -= pieceValue;
        }

        return materialScore;
    }

    /// <summary>
    /// Получить ценность фигуры с учетом здоровья
    /// </summary>
    private float GetPieceValue(PieceState piece)
    {
        float baseValue = piece.Type switch
        {
            PieceType.King => weights.KingWeight,
            PieceType.Queen => weights.QueenWeight,
            PieceType.Rook => weights.RookWeight,
            PieceType.Bishop => weights.BishopWeight,
            PieceType.Knight => weights.KnightWeight,
            PieceType.Pawn => weights.PawnWeight,
            _ => 100f
        };

        // Учитываем здоровье (поврежденные фигуры стоят меньше)
        float healthRatio = piece.MaxHealth > 0 ? (float)piece.Health / piece.MaxHealth : 0f;
        return baseValue * healthRatio;
    }

    /// <summary>
    /// Позиционные факторы
    /// </summary>
    private float EvaluatePositional(GameState state, int team)
    {
        float positionalScore = 0f;

        // Центральный контроль
        positionalScore += EvaluateCenterControl(state, team);

        // Развитие фигур
        positionalScore += EvaluatePieceDevelopment(state, team);

        // Безопасность короля
        positionalScore += EvaluateKingSafety(state, team);

        // Структура пешек
        positionalScore += EvaluatePawnStructure(state, team);

        return positionalScore;
    }

    /// <summary>
    /// Контроль центра
    /// </summary>
    private float EvaluateCenterControl(GameState state, int team)
    {
        float controlScore = 0f;

        // Центральные квадраты 4x4
        Vector2Int[] centerSquares =
        {
            new(3, 3), new(3, 4), new(4, 3), new(4, 4),
            new(2, 3), new(2, 4), new(5, 3), new(5, 4),
            new(3, 2), new(4, 2), new(3, 5), new(4, 5)
        };

        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (!piece.IsAlive) continue;

            // Фигуры в центре ценятся выше
            foreach (var center in centerSquares)
            {
                float distance = Vector2Int.Distance(piece.Position, center);
                if (distance <= 2f)
                {
                    controlScore += weights.CenterControl * (1f - distance / 2f);
                }
            }

            // Особенно ценятся фигуры в самом центре
            if (piece.Position.x >= 3 && piece.Position.x <= 4 &&
                piece.Position.y >= 3 && piece.Position.y <= 4)
            {
                controlScore += weights.CenterControl * 2f;
            }
        }

        return controlScore;
    }

    /// <summary>
    /// Развитие фигур (выход с начальных позиций)
    /// </summary>
    private float EvaluatePieceDevelopment(GameState state, int team)
    {
        float developmentScore = 0f;

        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (!piece.IsAlive || piece.Type == PieceType.Pawn) continue;

            // Фигуры, вышедшие со своей половины, развиты лучше
            if ((team == 0 && piece.Position.y > 1) || // Белые вышли вперед
                (team == 1 && piece.Position.y < 6))   // Черные вышли вперед
            {
                developmentScore += weights.PieceDevelopment;

                // Дополнительный бонус за фигуры в центре
                if (piece.Position.x >= 2 && piece.Position.x <= 5)
                {
                    developmentScore += weights.PieceDevelopment * 0.5f;
                }
            }
        }

        return developmentScore;
    }

    /// <summary>
    /// Безопасность короля
    /// </summary>
    private float EvaluateKingSafety(GameState state, int team)
    {
        float safetyScore = 0f;

        // Найти короля
        PieceState king = null;
        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (piece.Type == PieceType.King)
            {
                king = piece;
                break;
            }
        }

        if (king == null) return 0f;

        // Штраф за короля в центре доски (небезопасно)
        if (king.Position.x >= 2 && king.Position.x <= 5 &&
            king.Position.y >= 2 && king.Position.y <= 5)
        {
            safetyScore -= weights.KingSafety * 0.5f;
        }

        // Бонус за короля в углу/на краю (безопаснее)
        if (king.Position.x <= 1 || king.Position.x >= 6 ||
            king.Position.y <= 1 || king.Position.y >= 6)
        {
            safetyScore += weights.KingSafety * 0.3f;
        }

        // Штраф за открытого короля (мало своих фигур вокруг)
        int friendlyPiecesNearKing = CountFriendlyPiecesNear(state, king.Position, team, 2);
        safetyScore += (friendlyPiecesNearKing - 2) * weights.KingSafety * 0.2f;

        // Штраф за вражеские фигуры рядом с королем
        int enemyPiecesNearKing = CountEnemyPiecesNear(state, king.Position, team, 2);
        safetyScore -= enemyPiecesNearKing * weights.KingSafety * 0.5f;

        return safetyScore;
    }

    /// <summary>
    /// Структура пешек
    /// </summary>
    private float EvaluatePawnStructure(GameState state, int team)
    {
        float pawnScore = 0f;
        var pawns = new List<PieceState>();

        // Собираем все пешки команды
        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (piece.Type == PieceType.Pawn && piece.IsAlive)
            {
                pawns.Add(piece);
            }
        }

        if (pawns.Count == 0) return 0f;

        // Бонус за связанные пешки (рядом по горизонтали)
        foreach (var pawn in pawns)
        {
            // Проверяем соседние горизонтальные клетки
            Vector2Int left = pawn.Position + Vector2Int.left;
            Vector2Int right = pawn.Position + Vector2Int.right;

            bool hasLeftPawn = state.GetPieceAt(left)?.Type == PieceType.Pawn;
            bool hasRightPawn = state.GetPieceAt(right)?.Type == PieceType.Pawn;

            if (hasLeftPawn || hasRightPawn)
            {
                pawnScore += weights.PawnStructure * 0.5f;
            }

            // Штраф за изолированные пешки (нет пешек в соседних колонках)
            bool hasPawnInAdjacentColumn = false;
            for (int dx = -2; dx <= 2; dx++)
            {
                if (dx == 0) continue;

                Vector2Int checkPos = pawn.Position + new Vector2Int(dx, 0);
                var checkPiece = state.GetPieceAt(checkPos);
                if (checkPiece?.Type == PieceType.Pawn && checkPiece.Team == team)
                {
                    hasPawnInAdjacentColumn = true;
                    break;
                }
            }

            if (!hasPawnInAdjacentColumn)
            {
                pawnScore -= weights.PawnStructure;
            }
        }

        // Бонус за проходные пешки (далеко продвинутые)
        foreach (var pawn in pawns)
        {
            int advancement = (team == 0) ? pawn.Position.y : (7 - pawn.Position.y);
            pawnScore += advancement * weights.PawnStructure * 0.3f;
        }

        return pawnScore;
    }

    /// <summary>
    /// Мобильность и контроль
    /// </summary>
    private float EvaluateMobility(GameState state, int team)
    {
        float mobilityScore = 0f;

        // Количество возможных ходов
        int moveCount = MoveGenerator.GenerateAllMoves(state, team).Count;
        mobilityScore += moveCount * weights.Mobility;

        // Давление атаки
        mobilityScore += EvaluateAttackPressure(state, team);

        // Защитное покрытие
        mobilityScore += EvaluateDefenseCoverage(state, team);

        return mobilityScore;
    }

    /// <summary>
    /// Давление атаки на вражеские фигуры
    /// </summary>
    private float EvaluateAttackPressure(GameState state, int team)
    {
        float pressureScore = 0f;
        int opponentTeam = 1 - team;

        // Для каждой нашей фигуры считаем, сколько вражеских фигур она атакует
        foreach (var attacker in state.GetPiecesForTeam(team))
        {
            if (!attacker.IsAlive) continue;

            var attackPositions = MoveGenerator.GenerateAllMoves(state, team);
            // Фильтруем только атаки
            foreach (var move in attackPositions)
            {
                if (move.Type == GameMove.MoveType.Attack)
                {
                    var target = state.GetPieceAt(move.To);
                    if (target != null && target.Team == opponentTeam)
                    {
                        // Ценность атаки зависит от ценности цели
                        float targetValue = GetPieceValue(target);
                        pressureScore += weights.AttackPressure * (targetValue / 1000f);

                        // Дополнительный бонус за атаку на короля
                        if (target.Type == PieceType.King)
                        {
                            pressureScore += weights.AttackPressure * 5f;
                        }
                    }
                }
            }
        }

        return pressureScore;
    }

    /// <summary>
    /// Защитное покрытие своих фигур
    /// </summary>
    private float EvaluateDefenseCoverage(GameState state, int team)
    {
        float defenseScore = 0f;

        // Для каждой нашей фигуры считаем, сколько своих фигур ее защищают
        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (!piece.IsAlive) continue;

            int defenders = CountFriendlyPiecesNear(state, piece.Position, team, 1);
            defenseScore += defenders * weights.DefenseCoverage * 0.5f;
        }

        return defenseScore;
    }

    /// <summary>
    /// Здоровье и ресурсы
    /// </summary>
    private float EvaluateResources(GameState state, int team)
    {
        float resourceScore = 0f;

        // Общее здоровье команды
        float teamHealth = 0f;
        float opponentHealth = 0f;

        foreach (var piece in state.AllPieces)
        {
            if (!piece.IsAlive) continue;

            if (piece.Team == team)
                teamHealth += piece.Health;
            else
                opponentHealth += piece.Health;
        }

        resourceScore += (teamHealth - opponentHealth) * weights.HealthWeight;

        // Преимущество в стамине
        int myStamina = state.TeamStamina[team];
        int opponentStamina = state.TeamStamina[1 - team];
        resourceScore += (myStamina - opponentStamina) * weights.StaminaAdvantage;

        return resourceScore;
    }

    /// <summary>
    /// Тактические факторы
    /// </summary>
    private float EvaluateTactical(GameState state, int team)
    {
        float tacticalScore = 0f;

        // Штраф за висячие фигуры (не защищенные)
        tacticalScore += EvaluateHangingPieces(state, team);

        // Бонус за координацию фигур
        tacticalScore += EvaluatePieceCoordination(state, team);

        // Бонус за угрозу мата
        if (IsMateThreat(state, team))
        {
            tacticalScore += weights.MateThreat;
        }

        return tacticalScore;
    }

    /// <summary>
    /// Висячие фигуры (не защищенные)
    /// </summary>
    private float EvaluateHangingPieces(GameState state, int team)
    {
        float hangingScore = 0f;
        int opponentTeam = 1 - team;

        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (!piece.IsAlive || piece.Type == PieceType.King) continue;

            // Фигура считается висячей, если ее атакует враг и не защищает союзник
            bool isAttacked = false;
            bool isDefended = false;

            // Проверяем атаки врагов
            foreach (var enemy in state.GetPiecesForTeam(opponentTeam))
            {
                if (!enemy.IsAlive) continue;

                var enemyMoves = MoveGenerator.GenerateAllMoves(state, opponentTeam);
                foreach (var move in enemyMoves)
                {
                    if (move.Type == GameMove.MoveType.Attack && move.To == piece.Position)
                    {
                        isAttacked = true;
                        break;
                    }
                }
                if (isAttacked) break;
            }

            // Проверяем защиту союзников
            if (isAttacked)
            {
                int defenders = CountFriendlyPiecesNear(state, piece.Position, team, 2);
                isDefended = defenders > 1; // Сама фигура уже считается

                if (!isDefended)
                {
                    // Штраф зависит от ценности фигуры
                    float pieceValue = GetPieceValue(piece);
                    hangingScore += weights.HangingPiecePenalty * (pieceValue / 1000f);
                }
            }
        }

        return hangingScore;
    }

    /// <summary>
    /// Координация фигур
    /// </summary>
    private float EvaluatePieceCoordination(GameState state, int team)
    {
        float coordinationScore = 0f;
        var pieces = state.GetPiecesForTeam(team);

        // Бонус за фигуры, поддерживающие друг друга
        for (int i = 0; i < pieces.Count; i++)
        {
            for (int j = i + 1; j < pieces.Count; j++)
            {
                float distance = Vector2Int.Distance(pieces[i].Position, pieces[j].Position);
                if (distance <= 3f)
                {
                    coordinationScore += weights.PieceCoordination * (1f - distance / 3f);
                }
            }
        }

        return coordinationScore;
    }

    /// <summary>
    /// Проверить угрозу мата
    /// </summary>
    private bool IsMateThreat(GameState state, int team)
    {
        // Упрощенная проверка: если у противника очень мало ходов и король под шахом
        int opponentTeam = 1 - team;

        if (MoveGenerator.IsKingInCheck(state, opponentTeam))
        {
            var opponentMoves = MoveGenerator.GetLegalMoves(state, opponentTeam);
            if (opponentMoves.Count <= 2) // Очень мало ходов
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Рассчитать фазу игры (0 = начало, 1 = эндшпиль)
    /// </summary>
    private float CalculateGamePhase(GameState state)
    {
        // Основано на материальном балансе
        float totalMaterial = 0f;
        float maxMaterial = 0f;

        foreach (var piece in state.AllPieces)
        {
            if (!piece.IsAlive) continue;

            float pieceValue = GetPieceValue(piece);
            totalMaterial += pieceValue;

            // Максимальный возможный материал
            if (piece.Team == 0) // Белые
                maxMaterial += pieceValue;
        }

        // Нормализуем от 0 (начало) до 1 (эндшпиль)
        float phase = 1f - (totalMaterial / (maxMaterial * 2f));
        return Mathf.Clamp01(phase);
    }

    #region Вспомогательные методы

    /// <summary>
    /// Подсчитать союзных фигур рядом с позицией
    /// </summary>
    private int CountFriendlyPiecesNear(GameState state, Vector2Int position, int team, int radius)
    {
        int count = 0;

        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                if (dx == 0 && dy == 0) continue;

                Vector2Int checkPos = position + new Vector2Int(dx, dy);
                var piece = state.GetPieceAt(checkPos);

                if (piece != null && piece.Team == team && piece.IsAlive)
                {
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>
    /// Подсчитать вражеских фигур рядом с позицией
    /// </summary>
    private int CountEnemyPiecesNear(GameState state, Vector2Int position, int team, int radius)
    {
        int count = 0;
        int opponentTeam = 1 - team;

        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                if (dx == 0 && dy == 0) continue;

                Vector2Int checkPos = position + new Vector2Int(dx, dy);
                var piece = state.GetPieceAt(checkPos);

                if (piece != null && piece.Team == opponentTeam && piece.IsAlive)
                {
                    count++;
                }
            }
        }

        return count;
    }

    #endregion

    /// <summary>
    /// Детальная оценка позиции (для отладки)
    /// </summary>
    public EvaluationReport GetDetailedEvaluation(GameState state, int team)
    {
        var report = new EvaluationReport();

        report.MaterialScore = EvaluateMaterial(state, team);
        report.PositionalScore = EvaluatePositional(state, team);
        report.MobilityScore = EvaluateMobility(state, team);
        report.ResourceScore = EvaluateResources(state, team);
        report.TacticalScore = EvaluateTactical(state, team);
        report.GamePhase = CalculateGamePhase(state);
        report.TotalScore = report.MaterialScore + report.PositionalScore +
                           report.MobilityScore + report.ResourceScore +
                           report.TacticalScore;

        return report;
    }
}

/// <summary>
/// Отчет об оценке позиции (для анализа)
/// </summary>
public class EvaluationReport
{
    public float MaterialScore { get; set; }
    public float PositionalScore { get; set; }
    public float MobilityScore { get; set; }
    public float ResourceScore { get; set; }
    public float TacticalScore { get; set; }
    public float GamePhase { get; set; }
    public float TotalScore { get; set; }

    public override string ToString()
    {
        return $"Total: {TotalScore:F1} | Material: {MaterialScore:F1} | " +
               $"Position: {PositionalScore:F1} | Mobility: {MobilityScore:F1} | " +
               $"Resources: {ResourceScore:F1} | Tactical: {TacticalScore:F1} | " +
               $"Phase: {GamePhase:F2}";
    }
}