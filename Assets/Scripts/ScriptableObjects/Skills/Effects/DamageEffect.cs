[System.Serializable]
public class DamageEffect : SkillEffect
{
    public int damageAmount = 10;
    public AttackType attackType = AttackType.Magical; // по-умолчанию магический (настраиваемо в инспекторе)

    public override void Apply(TileComponent tile, PieceComponent user, SkillSO skill)
    {
        if (tile == null || tile.currentPiece == null) return;

        var target = tile.currentPiece.GetComponent<PieceComponent>();
        if (target != null && target.team != user.team)
        {
            target.TakeDamageOfType(damageAmount, attackType);
            LoggerManager.Instance.LogAction($"{user.GetDisplayName()} наносит {damageAmount} урона {target.GetDisplayName()} ({attackType})");
        }
    }
}