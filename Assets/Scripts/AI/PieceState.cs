using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Легковесное представление фигуры для Minimax
/// </summary>
public class PieceState
{
    // Идентификаторы
    public int Id { get; set; }
    public int Team { get; set; } // 0=белые, 1=черные
    public PieceType Type { get; set; }

    // Позиция на доске
    public Vector2Int Position { get; set; }

    // Характеристики
    public int Health { get; set; }
    public int MaxHealth { get; set; }
    public int Damage { get; set; }
    public int MoveCost { get; set; }
    public int AttackCost { get; set; }

    // Состояние
    public bool HasMoved { get; set; }
    public bool IsAlive => Health > 0;

    // Ссылки на паттерны (только для логики, не для Unity)
    public AttackPatternSO AttackPattern { get; set; }
    public MovementPatternSO MovementPattern { get; set; }

    /// <summary>
    /// Глубокое копирование фигуры
    /// </summary>
    public PieceState Clone()
    {
        return new PieceState
        {
            Id = this.Id,
            Team = this.Team,
            Type = this.Type,
            Position = new Vector2Int(this.Position.x, this.Position.y),
            Health = this.Health,
            MaxHealth = this.MaxHealth,
            Damage = this.Damage,
            MoveCost = this.MoveCost,
            AttackCost = this.AttackCost,
            HasMoved = this.HasMoved,
            AttackPattern = this.AttackPattern, // SO ссылка не копируется, но это OK
            MovementPattern = this.MovementPattern
        };
    }

    /// <summary>
    /// Получить базовую ценность фигуры (без учета здоровья)
    /// </summary>
    public float GetBaseValue()
    {
        return Type switch
        {
            PieceType.King => 1000f,
            PieceType.Queen => 90f,
            PieceType.Rook => 50f,
            PieceType.Bishop => 30f,
            PieceType.Knight => 30f,
            PieceType.Pawn => 10f,
            _ => 10f
        };
    }

    /// <summary>
    /// Получить полную ценность с учетом здоровья
    /// </summary>
    public float GetValue()
    {
        float healthRatio = MaxHealth > 0 ? (float)Health / MaxHealth : 0f;
        return GetBaseValue() * healthRatio;
    }

    public override string ToString()
    {
        return $"{Type} (Team {Team}) at {Position}, HP: {Health}/{MaxHealth}";
    }
}