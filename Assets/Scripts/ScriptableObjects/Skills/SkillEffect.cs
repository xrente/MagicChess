[System.Serializable]
public abstract class SkillEffect
{
    public abstract void Apply(TileComponent tile, PieceComponent user, SkillSO skill);
}