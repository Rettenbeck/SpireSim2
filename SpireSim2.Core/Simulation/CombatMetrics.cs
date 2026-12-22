namespace SpireSim2.Core;

/// <summary>Cold-path observation points; never stored in CombatState, events or
/// continuations. Observation must not influence simulation or consume RNG.</summary>
public enum CombatMetricKind : byte
{
    CardDrawn, ChosenPlay, AutoPlay, ExecutionStarted,
    EnergyGranted, EnergyExpired, EnergyRemoved,
    OutgoingDamage, IncomingDamage, BlockGained, BlockExpired,
    Reshuffle, OtherHpLost, HpGained
}

public readonly record struct CombatMetricCard(int EntityId, CardId Definition, bool Upgraded);

/// <summary>For damage: Amount is calculated nonnegative damage, Absorbed is
/// actual block consumed, HpLoss is actual HP reduction (before lethal deletion).
/// ChosenPlay.Amount is energy paid; other amounts are kind-specific.</summary>
public readonly record struct CombatMetric(CombatMetricKind Kind, long Amount,
    CombatMetricCard? Card = null, int Absorbed = 0, int HpLoss = 0);

/// <summary>Use on a dedicated real-combat simulator only. Values are detached;
/// no mutable state is exposed. Implementations must not throw, reenter the
/// simulator, mutate external combat objects or use simulation RNG.</summary>
public interface ICombatMetricSink
{
    void Record(in CombatMetric metric);
}
