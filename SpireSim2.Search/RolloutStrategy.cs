using SpireSim2.Core;

namespace SpireSim2.Search;

// Experimental rollout policy only. These choices do not change legal actions,
// UCT, the terminal evaluator, or the simulation's own RNG streams.
public enum RolloutStrategy { Uniform, Weighted, Mixed }

internal static class RolloutActionSelection
{
    internal const int ReferenceWeight = 4;
    internal static int ValidateWeight(int cardActionWeight) => cardActionWeight > 0
        ? cardActionWeight : throw new ArgumentOutOfRangeException(nameof(cardActionWeight));

    // Weight one is deliberately the exact Uniform path, not a remapped
    // weighted ticket draw (even if EndTurn is not the first legal action).
    internal static RolloutStrategy StrategyForWeight(int cardActionWeight) =>
        ValidateWeight(cardActionWeight) == 1 ? RolloutStrategy.Uniform : RolloutStrategy.Weighted;

    internal static RolloutStrategy Validate(RolloutStrategy strategy) =>
        strategy is RolloutStrategy.Uniform or RolloutStrategy.Weighted or RolloutStrategy.Mixed
            ? strategy : throw new ArgumentOutOfRangeException(nameof(strategy));

    // This small first experiment only biases voluntary EndTurn. Every other
    // legal action has equal positive weight (reference 4 vs EndTurn's 1). In the current simulator
    // these alternatives are PlayCard actions including each legal target.
    // No access to state, deck order, opponent RNG, card heuristics, or evaluator.
    internal static int Select(ReadOnlySpan<CombatAction> actions, RolloutStrategy strategy, ref Pcg32 rng,
        int cardActionWeight = ReferenceWeight)
    {
        if (strategy == RolloutStrategy.Uniform || cardActionWeight == 1 || actions.Length <= 1)
            return rng.NextInt(actions.Length);

        int end = -1;
        for (int i = 0; i < actions.Length; i++)
            if (actions[i].Type == ActionType.EndTurn) { end = i; break; }

        // Pending selections (including optional finish), or any context with
        // no EndTurn, retain exactly the same sampling/RNG as Uniform.
        // Mixed uses a fresh 50/50 coin for each voluntary EndTurn decision.
        if (end < 0 || (strategy == RolloutStrategy.Mixed && rng.NextInt(2) == 0))
            return rng.NextInt(actions.Length);

        // Pcg32.NextInt takes a positive Int32 bound; overflow must
        // throw rather than wrap or silently discard legal alternatives.
        int ticket = rng.NextInt(checked(1 + cardActionWeight * (actions.Length - 1)));
        if (ticket == 0) return end;
        int other = (ticket - 1) / cardActionWeight;
        return other < end ? other : other + 1;
    }
}
