using SpireSim2.Core;

namespace SpireSim2.Search;

public enum RolloutStatus { Victory, Defeat, ActionLimit, Cancelled }
public readonly record struct RolloutResult(RolloutStatus Status, double? Fitness, int Actions, int Turns, int RemainingHp);

// One workspace per worker; not thread-safe. No references to the working state escape.
// Samples legal decisions, not hidden worlds. The supplied root's simulation RNGs are preserved.
public sealed class RandomRollout(CombatSimulator simulator)
{
    private readonly CombatState working = new();
    private CombatAction[] buffer = new CombatAction[32];

    // rootMaxHp is the original search root's normalization, even when starting at a leaf.
    public RolloutResult Run(CombatState root, ITerminalEvaluator evaluator, int rootMaxHp,
        ref Pcg32 searchRng, int maxActions = 512, CancellationToken cancellationToken = default, List<CombatAction>? trace = null)
    {
        if (maxActions < 0 || rootMaxHp <= 0) throw new ArgumentOutOfRangeException();
        if (!root.IsAlive(root.PlayerId)) throw new ArgumentException("Valid player required", nameof(root));
        working.CopyFrom(root);
        int actions = 0;
        int startTurn = working.Turn;
        while (working.Outcome == CombatOutcome.Ongoing)
        {
            if (cancellationToken.IsCancellationRequested) return Finish(RolloutStatus.Cancelled, null);
            if (actions == maxActions) return Finish(RolloutStatus.ActionLimit, null);
            int count = simulator.GetLegalActions(working, buffer);
            if (count == 0) throw new InvalidOperationException("Ongoing state has no legal decisions");
            if (count > buffer.Length)
            {
                buffer = new CombatAction[count];
                simulator.GetLegalActions(working, buffer);
            }
            var action = buffer[searchRng.NextInt(count)];
            simulator.ApplyAction(working, action);
            trace?.Add(action);
            actions++;
        }
        double fitness = evaluator.Evaluate(working, rootMaxHp);
        if (!double.IsFinite(fitness)) throw new InvalidOperationException("Nonfinite fitness");
        return Finish(working.Outcome == CombatOutcome.Victory ? RolloutStatus.Victory : RolloutStatus.Defeat, fitness);

        RolloutResult Finish(RolloutStatus status, double? value) =>
            new(status, value, actions, working.Turn - startTurn, working.Creature(working.PlayerId).Hp);
    }
}
