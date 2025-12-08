using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Легковесное состояние игры для Minimax
/// </summary>
public class GameState
{
    public static GameState Instance;

    // Размер доски (8x8 как в шахматах)
    public const int BOARD_SIZE = 8;

    // Доска 8x8
    public PieceState[,] Board { get; private set; }

    // Текущая команда (0=белые, 1=черные)
    public int CurrentTeam { get; set; }

    // Стамина команд
    public int[] TeamStamina { get; set; }
    public int MaxStamina { get; set; } = 15;
    public int StaminaGainPerTurn { get; set; } = 5;

    // Список всех фигур для быстрого доступа
    public List<PieceState> AllPieces { get; private set; }

    // Счетчик ходов
    public int TurnNumber { get; set; }

    // Флаги состояния игры
    public bool IsGameOver { get; private set; }
    public int? WinningTeam { get; private set; } // null если игра не окончена

    /// <summary>
    /// Создать пустое состояние
    /// </summary>
    public GameState()
    {
        Board = new PieceState[BOARD_SIZE, BOARD_SIZE];
        TeamStamina = new int[2];
        AllPieces = new List<PieceState>();
        TurnNumber = 0;
    }

    void Awake()
    {
        Instance = this;
    }

    /// <summary>
    /// Захватить текущее состояние из реальной игры
    /// </summary>
    public static GameState CaptureCurrentState()
    {
        var state = new GameState();

        // Проверяем, что BoardManager существует
        if (BoardManager.Instance == null)
        {
            Debug.LogError("BoardManager.Instance is null!");
            return state;
        }

        // Копируем данные из BoardManager
        var board = BoardManager.Instance.board;
        if (board == null)
        {
            Debug.LogError("BoardManager.Instance.board is null!");
            return state;
        }

        // Проходим по всем клеткам
        for (int x = 0; x < BOARD_SIZE; x++)
        {
            for (int y = 0; y < BOARD_SIZE; y++)
            {
                var tile = board[x, y];
                if (tile == null) continue;

                if (tile.currentPiece != null)
                {
                    var pc = tile.currentPiece.GetComponent<PieceComponent>();
                    if (pc != null && pc.IsAlive)
                    {
                        var pieceState = CreatePieceState(pc, x, y);
                        state.Board[x, y] = pieceState;
                        state.AllPieces.Add(pieceState);
                    }
                }
            }
        }

        // Копируем данные из TurnManager
        if (TurnManager.Instance != null)
        {
            state.CurrentTeam = TurnManager.Instance.currentTeam;
            state.MaxStamina = TurnManager.Instance.maxStamina;
            state.StaminaGainPerTurn = TurnManager.Instance.staminaGainPerTurn;

            // Получаем стамину для обеих команд
            // Если нет прямого метода, можно использовать рефлексию или добавить метод в TurnManager
            state.TeamStamina[0] = GetTeamStamina(0);
            state.TeamStamina[1] = GetTeamStamina(1);
        }
        else
        {
            Debug.LogWarning("TurnManager.Instance is null! Using defaults.");
            state.CurrentTeam = 0;
            state.TeamStamina[0] = 10;
            state.TeamStamina[1] = 10;
        }

        state.TurnNumber = 0;
        state.UpdateGameStatus();

        Debug.Log($"GameState captured: {state.AllPieces.Count} pieces, team {state.CurrentTeam}'s turn");
        return state;
    }

    /// <summary>
    /// Создать PieceState из реального PieceComponent
    /// </summary>
    private static PieceState CreatePieceState(PieceComponent pc, int x, int y)
    {
        return new PieceState
        {
            Id = pc.GetInstanceID(),
            Team = pc.team,
            Type = pc.data.pieceType,
            Position = new Vector2Int(x, y),
            Health = pc.GetCurrentHealth(),
            MaxHealth = pc.GetMaxHealth(),
            Damage = pc.GetDamage(),
            MoveCost = pc.GetMoveCost(),
            AttackCost = pc.GetAttackCost(),
            HasMoved = pc.hasMoved,
            AttackPattern = pc.data.attackPattern,
            MovementPattern = pc.data.movementPattern
        };
    }

    /// <summary>
    /// Получить стамину команды (вспомогательный метод)
    /// </summary>
    private static int GetTeamStamina(int team)
    {
        if (TurnManager.Instance == null) return 10;

        // Если в TurnManager есть публичный метод для получения стамины команды
        // return TurnManager.Instance.GetTeamStamina(team);

        // Временное решение: для текущей команды используем GetCurrentStamina()
        // Для противоположной - оценка
        if (team == TurnManager.Instance.currentTeam)
        {
            return TurnManager.Instance.GetCurrentStamina();
        }
        else
        {
            // Оценка стамины оппонента (можно улучшить)
            return 10; // начальное значение
        }
    }

    /// <summary>
    /// Глубокое копирование состояния
    /// </summary>
    public GameState Clone()
    {
        var clone = new GameState
        {
            CurrentTeam = this.CurrentTeam,
            MaxStamina = this.MaxStamina,
            StaminaGainPerTurn = this.StaminaGainPerTurn,
            TurnNumber = this.TurnNumber + 1,
            IsGameOver = this.IsGameOver,
            WinningTeam = this.WinningTeam
        };

        // Копируем стамину
        clone.TeamStamina = new int[2];
        this.TeamStamina.CopyTo(clone.TeamStamina, 0);

        // Копируем доску и фигуры
        clone.Board = new PieceState[BOARD_SIZE, BOARD_SIZE];
        clone.AllPieces = new List<PieceState>();

        foreach (var piece in this.AllPieces)
        {
            if (piece.IsAlive)
            {
                var pieceClone = piece.Clone();
                clone.Board[pieceClone.Position.x, pieceClone.Position.y] = pieceClone;
                clone.AllPieces.Add(pieceClone);
            }
        }

        return clone;
    }

    /// <summary>
    /// Применить ход к состоянию
    /// </summary>
    public void ApplyMove(GameMove move)
    {
        if (IsGameOver) return;

        var piece = GetPieceAt(move.From);
        if (piece == null)
        {
            Debug.LogError($"Cannot apply move: no piece at {move.From}");
            return;
        }

        switch (move.Type)
        {
            case GameMove.MoveType.Move:
                ApplyMovement(piece, move.To);
                break;

            case GameMove.MoveType.Attack:
                ApplyAttack(piece, move.To);
                break;

                //case GameMove.MoveType.Skill:
                //    // Скиллы отключены для ВКР
                //    break;
        }

        // Обновляем статус игры
        UpdateGameStatus();
    }

    /// <summary>
    /// Применить перемещение
    /// </summary>
    private void ApplyMovement(PieceState piece, Vector2Int targetPos)
    {
        // Проверяем, что целевая клетка внутри доски
        if (!IsPositionValid(targetPos))
        {
            Debug.LogError($"Invalid target position for move: {targetPos}");
            return;
        }

        // Проверяем стамину
        if (TeamStamina[CurrentTeam] < piece.MoveCost)
        {
            Debug.LogError($"Not enough stamina for move: {TeamStamina[CurrentTeam]} < {piece.MoveCost}");
            return;
        }

        // Тратим стамину
        TeamStamina[CurrentTeam] -= piece.MoveCost;

        // Очищаем старую позицию
        Board[piece.Position.x, piece.Position.y] = null;

        piece.Position = targetPos;
        piece.HasMoved = true;

        // Занимаем новую клетку
        Board[targetPos.x, targetPos.y] = piece;

        Debug.Log($"Applied move: {piece.Type} from {piece.Position} to {targetPos}");
    }

    /// <summary>
    /// Применить атаку
    /// </summary>
    private void ApplyAttack(PieceState attacker, Vector2Int targetPos)
    {
        // Проверяем стамину
        if (TeamStamina[CurrentTeam] < attacker.AttackCost)
        {
            Debug.LogError($"Not enough stamina for attack: {TeamStamina[CurrentTeam]} < {attacker.AttackCost}");
            return;
        }

        var target = GetPieceAt(targetPos);
        if (target == null || target.Team == attacker.Team)
        {
            Debug.LogError($"Invalid attack target at {targetPos}");
            return;
        }

        // Тратим стамину
        TeamStamina[CurrentTeam] -= attacker.AttackCost;

        // Наносим урон
        int originalHealth = target.Health;
        target.Health -= attacker.Damage;

        Debug.Log($"Applied attack: {attacker.Type} ({attacker.Damage} dmg) -> {target.Type}, HP: {originalHealth} -> {target.Health}");

        // Если цель убита, удаляем ее
        if (target.Health <= 0)
        {
            RemovePiece(target);
        }
    }

    /// <summary>
    /// Удалить фигуру с доски
    /// </summary>
    private void RemovePiece(PieceState piece)
    {
        Board[piece.Position.x, piece.Position.y] = null;
        AllPieces.Remove(piece);

        Debug.Log($"Piece removed: {piece.Type} at {piece.Position}");
    }

    /// <summary>
    /// Завершить ход (как в TurnManager.EndTurn)
    /// </summary>
    private void EndTurn()
    {
        // Добавляем стамину текущей команде (которая только что сходила)
        TeamStamina[CurrentTeam] = Mathf.Min(
            TeamStamina[CurrentTeam] + StaminaGainPerTurn,
            MaxStamina
        );

        // Переключаем команду
        CurrentTeam = 1 - CurrentTeam;

        TurnNumber++;

        Debug.Log($"Turn ended. Now team {CurrentTeam}'s turn. Stamina: {TeamStamina[CurrentTeam]}");
    }

    /// <summary>
    /// Проверить валидность позиции
    /// </summary>
    public bool IsPositionValid(Vector2Int pos)
    {
        return pos.x >= 0 && pos.x < BOARD_SIZE &&
               pos.y >= 0 && pos.y < BOARD_SIZE;
    }

    /// <summary>
    /// Получить фигуру по позиции
    /// </summary>
    public PieceState GetPieceAt(Vector2Int pos)
    {
        if (!IsPositionValid(pos)) return null;
        return Board[pos.x, pos.y];
    }

    /// <summary>
    /// Обновить статус игры (мат, пат)
    /// </summary>
    private void UpdateGameStatus()
    {
        // Проверяем наличие королей
        bool hasWhiteKing = false;
        bool hasBlackKing = false;

        foreach (var piece in AllPieces)
        {
            if (piece.Type == PieceType.King)
            {
                if (piece.Team == 0) hasWhiteKing = true;
                else hasBlackKing = true;
            }
        }

        // Если у какой-то команды нет короля - игра окончена
        if (!hasWhiteKing)
        {
            IsGameOver = true;
            WinningTeam = 1; // Черные победили
            Debug.Log("Game over: Black wins (white king captured)");
        }
        else if (!hasBlackKing)
        {
            IsGameOver = true;
            WinningTeam = 0; // Белые победили
            Debug.Log("Game over: White wins (black king captured)");
        }
    }

    /// <summary>
    /// Получить все фигуры команды
    /// </summary>
    public List<PieceState> GetPiecesForTeam(int team)
    {
        var result = new List<PieceState>();
        foreach (var piece in AllPieces)
        {
            if (piece.Team == team && piece.IsAlive)
                result.Add(piece);
        }
        return result;
    }

    /// <summary>
    /// Получить все фигуры противника
    /// </summary>
    public List<PieceState> GetOpponentPieces(int team)
    {
        return GetPiecesForTeam(1 - team);
    }

    /// <summary>
    /// Отладочный вывод состояния
    /// </summary>
    public void PrintState()
    {
        Debug.Log($"=== GameState (Turn {TurnNumber}) ===");
        Debug.Log($"Current team: {CurrentTeam}");
        Debug.Log($"Stamina: White={TeamStamina[0]}, Black={TeamStamina[1]}");
        Debug.Log($"Pieces alive: {AllPieces.Count}");

        // Вывод доски в консоль
        string boardStr = "\nBoard:\n";
        for (int y = BOARD_SIZE - 1; y >= 0; y--)
        {
            for (int x = 0; x < BOARD_SIZE; x++)
            {
                var piece = Board[x, y];
                if (piece == null)
                    boardStr += ". ";
                else
                    boardStr += GetPieceSymbol(piece) + " ";
            }
            boardStr += "\n";
        }

        Debug.Log(boardStr);
    }

    /// <summary>
    /// Символ фигуры для отладки
    /// </summary>
    private string GetPieceSymbol(PieceState piece)
    {
        char symbol = piece.Type switch
        {
            PieceType.King => 'K',
            PieceType.Queen => 'Q',
            PieceType.Rook => 'R',
            PieceType.Bishop => 'B',
            PieceType.Knight => 'N',
            PieceType.Pawn => 'P',
            _ => '?'
        };

        // Для белых - заглавная, для черных - строчная
        char teamSymbol = piece.Team == 0 ? char.ToUpper(symbol) : char.ToLower(symbol);
        return teamSymbol.ToString(); // Преобразуем char в string
    }

    /// <summary>
    /// Получить все возможные ходы для текущей команды
    /// </summary>
    public List<GameMove> GetAllPossibleMoves()
    {
        return MoveGenerator.GenerateAllMoves(this, CurrentTeam);
    }

    /// <summary>
    /// Получить только легальные ходы (не ведущие к шаху)
    /// </summary>
    public List<GameMove> GetLegalMoves()
    {
        return MoveGenerator.GetLegalMoves(this, CurrentTeam);
    }

    /// <summary>
    /// Проверить, находится ли текущий король под шахом
    /// </summary>
    public bool IsCurrentKingInCheck()
    {
        return MoveGenerator.IsKingInCheck(this, CurrentTeam);
    }

    /// <summary>
    /// Проверить на мат
    /// </summary>
    public bool IsCheckmate()
    {
        return MoveGenerator.IsCheckmate(this, CurrentTeam);
    }

    /// <summary>
    /// Проверить на пат
    /// </summary>
    public bool IsStalemate()
    {
        return MoveGenerator.IsStalemate(this, CurrentTeam);
    }
}