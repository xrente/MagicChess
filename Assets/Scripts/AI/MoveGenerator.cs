using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Генератор всех возможных ходов для состояния игры
/// </summary>
public static class MoveGenerator
{
    /// <summary>
    /// Сгенерировать все возможные ходы для команды
    /// </summary>
    public static List<GameMove> GenerateAllMoves(GameState state, int team)
    {
        var moves = new List<GameMove>();

        // Если игра окончена или не наш ход - возвращаем пустой список
        if (state.IsGameOver || state.CurrentTeam != team)
            return moves;

        // Получаем все фигуры команды
        var teamPieces = state.GetPiecesForTeam(team);

        foreach (var piece in teamPieces)
        {
            if (!piece.IsAlive) continue;

            // 1. Ходы перемещения
            if (state.TeamStamina[team] >= piece.MoveCost)
            {
                var movePositions = GenerateMovePositions(state, piece);
                foreach (var targetPos in movePositions)
                {
                    moves.Add(new GameMove(
                        from: piece.Position,
                        to: targetPos,
                        type: GameMove.MoveType.Move,
                        pieceId: piece.Id
                    ));
                }
            }

            // 2. Ходы атаки
            if (state.TeamStamina[team] >= piece.AttackCost)
            {
                var attackPositions = GenerateAttackPositions(state, piece);
                foreach (var targetPos in attackPositions)
                {
                    // Проверяем, что на целевой клетке стоит враг
                    var targetPiece = state.GetPieceAt(targetPos);
                    if (targetPiece != null && targetPiece.Team != team)
                    {
                        moves.Add(new GameMove(
                            from: piece.Position,
                            to: targetPos,
                            type: GameMove.MoveType.Attack,
                            pieceId: piece.Id
                        ));
                    }
                }
            }
        }

        return moves;
    }

    /// <summary>
    /// Сгенерировать возможные позиции для перемещения фигуры
    /// </summary>
    private static List<Vector2Int> GenerateMovePositions(GameState state, PieceState piece)
    {
        var positions = new List<Vector2Int>();

        if (piece.MovementPattern == null)
        {
            Debug.LogWarning($"Piece {piece.Type} has no movement pattern!");
            return positions;
        }

        // Используем упрощенную логику перемещения (без GameObject)
        // Адаптируем логику из MovementPatternSO.GetAvailableTiles

        int range = GetMovementRange(piece);
        bool allowDiagonal = AllowsDiagonalMovement(piece);
        bool allowStraight = AllowsStraightMovement(piece);
        bool forwardOnly = IsForwardOnly(piece);
        bool stopOnCollision = true; // По умолчанию

        // Если это пешка на первом ходу
        if (piece.Type == PieceType.Pawn && !piece.HasMoved && range == 1)
        {
            // Пешка может двигаться на 2 клетки вперед
            range = 2;
            forwardOnly = true;
        }

        // Генерация ходов на основе паттерна
        if (allowStraight)
        {
            AddStraightMoves(state, piece, positions, range, forwardOnly, stopOnCollision);
        }

        if (allowDiagonal)
        {
            AddDiagonalMoves(state, piece, positions, range, forwardOnly, stopOnCollision);
        }

        // Для коня особый случай
        if (piece.Type == PieceType.Knight)
        {
            AddKnightMoves(state, piece, positions);
        }

        // Фильтруем позиции: клетка должна быть пустой
        positions.RemoveAll(pos => state.GetPieceAt(pos) != null);

        return positions;
    }

    /// <summary>
    /// Сгенерировать возможные позиции для атаки фигуры
    /// </summary>
    public static List<Vector2Int> GenerateAttackPositions(GameState state, PieceState piece)
    {
        var positions = new List<Vector2Int>();

        if (piece.AttackPattern == null)
        {
            Debug.LogWarning($"Piece {piece.Type} has no attack pattern!");
            return positions;
        }

        // Используем упрощенную логику атаки (без GameObject)
        // Адаптируем логику из AttackPatternSO.GetAttackableTiles

        int range = GetAttackRange(piece);
        bool allowDiagonal = AllowsDiagonalAttack(piece);
        bool allowStraight = AllowsStraightAttack(piece);
        bool canPierce = CanPierceThroughEnemies(piece);

        // Прямые атаки
        if (allowStraight)
        {
            AddStraightAttacks(state, piece, positions, range, canPierce);
        }

        // Диагональные атаки
        if (allowDiagonal)
        {
            AddDiagonalAttacks(state, piece, positions, range, canPierce);
        }

        // Для пешки особые правила атаки
        if (piece.Type == PieceType.Pawn)
        {
            AddPawnAttacks(state, piece, positions);
        }

        // Для коня особые правила атаки
        if (piece.Type == PieceType.Knight)
        {
            AddKnightAttacks(state, piece, positions);
        }

        return positions;
    }

    #region Movement Helpers

    private static int GetMovementRange(PieceState piece)
    {
        // Базовые диапазоны для фигур
        return piece.Type switch
        {
            PieceType.Pawn => 1,
            PieceType.Knight => 1, // Конь прыгает, но для упрощения
            PieceType.Bishop => 8, // По диагонали до края
            PieceType.Rook => 8,   // По прямой до края
            PieceType.Queen => 8,  // Любое направление
            PieceType.King => 1,
            _ => 1
        };
    }

    private static bool AllowsDiagonalMovement(PieceState piece)
    {
        return piece.Type switch
        {
            PieceType.Bishop => true,
            PieceType.Queen => true,
            PieceType.King => true,
            _ => false
        };
    }

    private static bool AllowsStraightMovement(PieceState piece)
    {
        return piece.Type switch
        {
            PieceType.Rook => true,
            PieceType.Queen => true,
            PieceType.King => true,
            PieceType.Pawn => true,
            _ => false
        };
    }

    private static bool IsForwardOnly(PieceState piece)
    {
        return piece.Type == PieceType.Pawn;
    }

    private static void AddStraightMoves(GameState state, PieceState piece,
        List<Vector2Int> positions, int range, bool forwardOnly, bool stopOnCollision)
    {
        Vector2Int[] directions =
        {
            Vector2Int.up, Vector2Int.down,
            Vector2Int.left, Vector2Int.right
        };

        foreach (var dir in directions)
        {
            // Для пешки только вперед
            if (forwardOnly)
            {
                bool isForward = (piece.Team == 0 && dir == Vector2Int.up) ||
                                (piece.Team == 1 && dir == Vector2Int.down);
                if (!isForward) continue;
            }

            Vector2Int current = piece.Position;

            for (int i = 1; i <= range; i++)
            {
                current += dir;
                if (!state.IsPositionValid(current)) break;

                // Проверяем, занята ли клетка
                if (state.GetPieceAt(current) != null)
                {
                    if (stopOnCollision) break;
                    else continue;
                }

                positions.Add(current);
            }
        }
    }

    private static void AddDiagonalMoves(GameState state, PieceState piece,
        List<Vector2Int> positions, int range, bool forwardOnly, bool stopOnCollision)
    {
        Vector2Int[] directions =
        {
            new Vector2Int(1, 1), new Vector2Int(-1, 1),
            new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        foreach (var dir in directions)
        {
            Vector2Int current = piece.Position;

            for (int i = 1; i <= range; i++)
            {
                current += dir;
                if (!state.IsPositionValid(current)) break;

                // Проверяем, занята ли клетка
                if (state.GetPieceAt(current) != null)
                {
                    if (stopOnCollision) break;
                    else continue;
                }

                positions.Add(current);
            }
        }
    }

    private static void AddKnightMoves(GameState state, PieceState piece, List<Vector2Int> positions)
    {
        // Ходы коня (буквой "Г")
        Vector2Int[] knightMoves =
        {
            new Vector2Int(2, 1), new Vector2Int(1, 2),
            new Vector2Int(-1, 2), new Vector2Int(-2, 1),
            new Vector2Int(-2, -1), new Vector2Int(-1, -2),
            new Vector2Int(1, -2), new Vector2Int(2, -1)
        };

        foreach (var move in knightMoves)
        {
            Vector2Int target = piece.Position + move;
            if (state.IsPositionValid(target) && state.GetPieceAt(target) == null)
            {
                positions.Add(target);
            }
        }
    }

    #endregion

    #region Attack Helpers

    private static int GetAttackRange(PieceState piece)
    {
        if (piece.AttackPattern != null)
        {
            // Используем поле range из AttackPatternSO
            return piece.AttackPattern.range;
        }

        // Fallback для старых фигур без AttackPattern
        return piece.Type switch
        {
            PieceType.Pawn => 1,
            PieceType.Knight => 1,
            PieceType.King => 1,
            _ => 8
        };
    }

    private static bool AllowsDiagonalAttack(PieceState piece)
    {
        if (piece.AttackPattern != null)
        {
            return piece.AttackPattern.allowDiagonal;
        }

        // Fallback
        return piece.Type switch
        {
            PieceType.Pawn => false, // По умолчанию для пешки
            PieceType.Bishop => true,
            PieceType.Queen => true,
            PieceType.King => true,
            _ => false
        };
    }

    private static bool AllowsStraightAttack(PieceState piece)
    {
        if (piece.AttackPattern != null)
        {
            return piece.AttackPattern.allowStraight;
        }

        // Fallback
        return piece.Type switch
        {
            PieceType.Pawn => true, // По умолчанию для пешки
            PieceType.Rook => true,
            PieceType.Queen => true,
            PieceType.King => true,
            _ => false
        };
    }

    private static bool CanPierceThroughEnemies(PieceState piece)
    {
        if (piece.AttackPattern != null)
        {
            return piece.AttackPattern.canPierceThroughEnemies;
        }

        return false; // По умолчанию не может
    }

    private static void AddStraightAttacks(GameState state, PieceState piece,
        List<Vector2Int> positions, int range, bool canPierce)
    {
        Vector2Int[] directions =
        {
            Vector2Int.up, Vector2Int.down,
            Vector2Int.left, Vector2Int.right
        };

        foreach (var dir in directions)
        {
            Vector2Int current = piece.Position;

            for (int i = 1; i <= range; i++)
            {
                current += dir;
                if (!state.IsPositionValid(current)) break;

                positions.Add(current);

                // Если нельзя пробивать и на клетке есть фигура - останавливаемся
                if (!canPierce && state.GetPieceAt(current) != null)
                    break;
            }
        }
    }

    private static void AddDiagonalAttacks(GameState state, PieceState piece,
        List<Vector2Int> positions, int range, bool canPierce)
    {
        Vector2Int[] directions =
        {
            new Vector2Int(1, 1), new Vector2Int(-1, 1),
            new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        foreach (var dir in directions)
        {
            Vector2Int current = piece.Position;

            for (int i = 1; i <= range; i++)
            {
                current += dir;
                if (!state.IsPositionValid(current)) break;

                positions.Add(current);

                // Если нельзя пробивать и на клетке есть фигура - останавливаемся
                if (!canPierce && state.GetPieceAt(current) != null)
                    break;
            }
        }
    }

    private static void AddPawnAttacks(GameState state, PieceState piece, List<Vector2Int> positions)
    {
        // ИСПОЛЬЗУЕМ ДАННЫЕ ИЗ AttackPatternSO
        int range = GetAttackRange(piece);
        bool allowDiagonal = AllowsDiagonalAttack(piece);
        bool allowStraight = AllowsStraightAttack(piece);
        bool canPierce = CanPierceThroughEnemies(piece);

        // Логируем для отладки
        Debug.Log($"Пешка атакует: range={range}, diagonal={allowDiagonal}, straight={allowStraight}, pierce={canPierce}");

        // Генерируем атаки на основе AttackPatternSO
        if (allowStraight)
        {
            // Прямые атаки (ваш случай для пешки)
            int forwardDir = piece.Team == 0 ? 1 : -1; // Белые вверх, черные вниз

            // Атаки прямо вперед
            for (int i = 1; i <= range; i++)
            {
                Vector2Int target = piece.Position + new Vector2Int(0, forwardDir * i);

                if (!state.IsPositionValid(target)) break;

                positions.Add(target);

                // Если не может пробивать - останавливаемся на первой занятой клетке
                if (!canPierce && state.GetPieceAt(target) != null)
                    break;
            }

            // Если range > 1, пешка может атаковать и в стороны
            if (range > 1)
            {
                // Боковые атаки
                Vector2Int[] sideDirections = { Vector2Int.left, Vector2Int.right };

                foreach (var dir in sideDirections)
                {
                    for (int i = 1; i <= range; i++)
                    {
                        Vector2Int target = piece.Position + dir * i;

                        if (!state.IsPositionValid(target)) break;

                        positions.Add(target);

                        if (!canPierce && state.GetPieceAt(target) != null)
                            break;
                    }
                }
            }
        }

        if (allowDiagonal)
        {
            // Диагональные атаки (стандартные шахматные)
            int forwardDir = piece.Team == 0 ? 1 : -1;

            Vector2Int[] diagonalDirections =
            {
            new Vector2Int(1, forwardDir),
            new Vector2Int(-1, forwardDir)
        };

            foreach (var dir in diagonalDirections)
            {
                for (int i = 1; i <= range; i++)
                {
                    Vector2Int target = piece.Position + dir * i;

                    if (!state.IsPositionValid(target)) break;

                    positions.Add(target);

                    if (!canPierce && state.GetPieceAt(target) != null)
                        break;
                }
            }
        }

        // Если ни прямые, ни диагональные не разрешены, но пешка должна как-то атаковать
        if (!allowStraight && !allowDiagonal)
        {
            Debug.LogWarning($"Пешка {piece.Id} не имеет разрешенных направлений атаки!");

            // Fallback: соседние клетки (включая диагонали)
            Vector2Int[] allDirections = {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right,
            new Vector2Int(1, 1), new Vector2Int(-1, 1),
            new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

            foreach (var dir in allDirections)
            {
                Vector2Int target = piece.Position + dir;
                if (state.IsPositionValid(target))
                {
                    positions.Add(target);
                }
            }
        }
    }

    /// <summary>
    /// Добавить стандартные атаки на основе паттерна (общая логика)
    /// </summary>
    private static void AddStandardAttacksBasedOnPattern(GameState state, PieceState piece, List<Vector2Int> positions)
    {
        // Эта функция дублирует логику из AttackPatternSO.GetAttackableTiles
        // но без GameObject

        int range = GetAttackRange(piece);
        bool allowDiagonal = AllowsDiagonalAttack(piece);
        bool allowStraight = AllowsStraightAttack(piece);
        bool canPierce = CanPierceThroughEnemies(piece);

        // Прямые атаки
        if (allowStraight)
        {
            AddStraightAttacks(state, piece, positions, range, canPierce);
        }

        // Диагональные атаки
        if (allowDiagonal)
        {
            AddDiagonalAttacks(state, piece, positions, range, canPierce);
        }
    }

    // В MoveGenerator.cs ЗАМЕНЯЕМ AddKnightAttacks:
    private static void AddKnightAttacks(GameState state, PieceState piece, List<Vector2Int> positions)
    {
        // НЕ используем шахматные правила для коня!
        // Вместо этого используем общую логику на основе AttackPatternSO

        int range = GetAttackRange(piece);
        bool allowDiagonal = AllowsDiagonalAttack(piece);
        bool allowStraight = AllowsStraightAttack(piece);
        bool canPierce = CanPierceThroughEnemies(piece);

        Debug.Log($"Конь атакует: range={range}, diagonal={allowDiagonal}, straight={allowStraight}, pierce={canPierce}");

        // Используем ту же логику, что и для других фигур
        if (allowStraight)
        {
            AddStraightAttacks(state, piece, positions, range, canPierce);
        }

        if (allowDiagonal)
        {
            AddDiagonalAttacks(state, piece, positions, range, canPierce);
        }

        // Если ни одно направление не разрешено, добавляем соседние клетки как fallback
        if (!allowStraight && !allowDiagonal)
        {
            Debug.LogWarning($"Конь {piece.Id} не имеет разрешенных направлений атаки!");
            AddAdjacentCells(state, piece.Position, positions);
        }
    }

    // В MoveGenerator.cs добавляем:
    /// <summary>
    /// Добавить все соседние клетки (для фигур без четкого паттерна)
    /// </summary>
    private static void AddAdjacentCells(GameState state, Vector2Int position, List<Vector2Int> positions)
    {
        Vector2Int[] allDirections = {
        Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right,
        new Vector2Int(1, 1), new Vector2Int(-1, 1),
        new Vector2Int(1, -1), new Vector2Int(-1, -1)
    };

        foreach (var dir in allDirections)
        {
            Vector2Int target = position + dir;
            if (state.IsPositionValid(target))
            {
                positions.Add(target);
            }
        }
    }

    #endregion

    /// <summary>
    /// Быстрая оценка количества возможных ходов (для эвристики)
    /// </summary>
    public static int CountMobility(GameState state, int team)
    {
        return GenerateAllMoves(state, team).Count;
    }

    /// <summary>
    /// Проверить, находится ли король под шахом
    /// </summary>
    public static bool IsKingInCheck(GameState state, int team)
    {
        // Найти короля команды
        PieceState king = null;
        foreach (var piece in state.GetPiecesForTeam(team))
        {
            if (piece.Type == PieceType.King)
            {
                king = piece;
                break;
            }
        }

        if (king == null) return false; // Короля нет - мат

        // Получить все атаки противника
        int opponentTeam = 1 - team;
        var opponentPieces = state.GetPiecesForTeam(opponentTeam);

        foreach (var opponent in opponentPieces)
        {
            var attackPositions = GenerateAttackPositions(state, opponent);
            if (attackPositions.Contains(king.Position))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Считает, сколько атакующих ходов (псевдо-атак) у opponentTeam попадают на клетку pos в данном состоянии.
    /// Использует GenerateAttackPositions для каждой вражеской фигуры.
    /// </summary>
    public static int CountAttacksOnSquare(GameState state, Vector2Int pos, int opponentTeam)
    {
        int count = 0;
        var oppPieces = state.GetPiecesForTeam(opponentTeam);
        foreach (var opp in oppPieces)
        {
            if (!opp.IsAlive) continue;
            var attacks = GenerateAttackPositions(state, opp);
            if (attacks.Contains(pos)) count++;
        }
        return count;
    }

    /// <summary>
    /// Отфильтровать ходы, оставив только легальные (не ведущие к шаху)
    /// </summary>
    public static List<GameMove> GetLegalMoves(GameState state, int team)
    {
        var allMoves = GenerateAllMoves(state, team);
        var legalMoves = new List<GameMove>();

        foreach (var move in allMoves)
        {
            // Симулируем ход
            var simulatedState = state.Clone();
            simulatedState.ApplyMove(move);

            // Проверяем, не остается ли наш король под шахом
            if (!IsKingInCheck(simulatedState, team))
            {
                legalMoves.Add(move);
            }
        }

        return legalMoves;
    }

    /// <summary>
    /// Проверить, есть ли у команды легальные ходы
    /// </summary>
    public static bool HasLegalMoves(GameState state, int team)
    {
        return GetLegalMoves(state, team).Count > 0;
    }

    /// <summary>
    /// Проверить состояние мата
    /// </summary>
    public static bool IsCheckmate(GameState state, int team)
    {
        return IsKingInCheck(state, team) && !HasLegalMoves(state, team);
    }

    /// <summary>
    /// Проверить состояние пата
    /// </summary>
    public static bool IsStalemate(GameState state, int team)
    {
        return !IsKingInCheck(state, team) && !HasLegalMoves(state, team);
    }
}