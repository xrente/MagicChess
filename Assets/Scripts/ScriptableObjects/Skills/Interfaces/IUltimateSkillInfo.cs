public interface IUltimateSkillInfo
{
    int MaxCharge { get; }
    int ChargePerHit { get; }
    int ChargePerBeingHit { get; }
    int ChargePerTurn { get; }

    bool RequiresMana { get; }
    int ManaCost { get; }

    // ѕроверка, можно ли использовать сейчас (ультимейт может иметь свою логику)
    bool CanBeUsed(UnityEngine.Component userComponent, int currentCharge);
}