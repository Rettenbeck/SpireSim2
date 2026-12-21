namespace SpireSim2.Core;

/// <summary>Detached logical data for an exact, privileged world; not an observation.
/// Array indices are logical entity/slot IDs or enum ordinals, not backing capacities.
/// Mutable arrays belong to the caller. Capture/Restore never retain their storage.</summary>
public sealed record CombatSnapshot
{
    public required Entity[] Entities { get; init; }
    public required CreatureState[] Creatures { get; init; }
    public required CardState[] Cards { get; init; }
    public required OwnedState[][] OwnedSlots { get; init; }
    public required Attribute[][] Attributes { get; init; }
    public required int[][] Piles { get; init; }
    public required int[] EnemyIds { get; init; }
    public required int[][] Subscribers { get; init; }
    public required EffectInstance[] Effects { get; init; }
    public required int PlayerId { get; init; }
    public required PlayerState Player { get; init; }
    public required int Turn { get; init; }
    public required bool IsPlayerTurn { get; init; }
    public required CombatOutcome Outcome { get; init; }
    public required PendingDecision PendingDecision { get; init; }
    public required RandomStreamSnapshot DeckRng { get; init; }
    public required RandomStreamSnapshot EnemyRng { get; init; }
    public required RandomStreamSnapshot EffectRng { get; init; }
}

public readonly record struct RandomStreamSnapshot(ulong State, ulong Increment);
