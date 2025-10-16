[System.Serializable]
public class HealEffect : SkillEffect
{
    public int healAmount = 10;

    public override void Apply(TileComponent tile, PieceComponent user, SkillSO skill)
    {
        if (tile == null || tile.currentPiece == null) return;

        var target = tile.currentPiece?.GetComponent<PieceComponent>();
        if (target != null && target.team == user.team)
        {
            target.Heal(healAmount);
            LoggerManager.Instance.LogAttack($"{user.GetDisplayName()} лечит {target.GetDisplayName()} на {healAmount} HP");
        }
    }
}