using UnityEngine;

/// <summary>
/// Представление хода для Minimax
/// </summary>
public struct GameMove
{
    public Vector2Int From;
    public Vector2Int To;
    public MoveType Type;
    public int PieceId;

    public enum MoveType
    {
        Move,       // Перемещение
        Attack,     // Атака
        Skill       // Использование скилла (отключено для ВКР)
    }

    public GameMove(Vector2Int from, Vector2Int to, MoveType type, int pieceId)
    {
        From = from;
        To = to;
        Type = type;
        PieceId = pieceId;
    }

    public override string ToString()
    {
        string typeStr = Type switch
        {
            MoveType.Move => "Move",
            MoveType.Attack => "Attack",
            MoveType.Skill => "Skill",
            _ => "Unknown"
        };

        return $"{typeStr}: {From} -> {To} (Piece {PieceId})";
    }

    /// <summary>
    /// Сравнение ходов (для устранения дубликатов)
    /// </summary>
    public override bool Equals(object obj)
    {
        if (!(obj is GameMove)) return false;

        var other = (GameMove)obj;
        return From.Equals(other.From) &&
               To.Equals(other.To) &&
               Type == other.Type &&
               PieceId == other.PieceId;
    }

    public override int GetHashCode()
    {
        return (From.GetHashCode() * 397) ^
               (To.GetHashCode() * 397) ^
               ((int)Type * 397) ^
               PieceId;
    }
}