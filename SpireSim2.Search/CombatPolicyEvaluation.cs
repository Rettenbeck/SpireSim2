using System.Diagnostics;
using SpireSim2.Core;

namespace SpireSim2.Search;

public enum PolicyOutcome { Victory, Defeat, ActionLimit, MissingRecommendation }
public readonly record struct PolicyCombatResult(PolicyOutcome Outcome, double? Fitness, int Hp,
    int Actions, int Turns, int Searches, long SearchActions, long CompletedIterations,
    int IncompleteSearches, int BudgetStops, TimeSpan SearchTime, TimeSpan Elapsed);

// Evaluation harness only: fresh search at every actual decision, no tree reuse.
public sealed class CombatPolicyEvaluation(CombatSimulator simulator)
{
    public PolicyCombatResult Run(CombatState root, int iterations, ulong seed, int maxActions = 512)
    {
        if (iterations < 0 || maxActions < 0) throw new ArgumentOutOfRangeException();
        var clock = Stopwatch.StartNew();
        var evaluator = new HpEvaluator();
        int maxHp = root.Creature(root.PlayerId).MaxHp;
        var rng = new Pcg32(seed, 17);
        if (iterations == 0)
        {
            var r = new RandomRollout(simulator).Run(root, evaluator, maxHp, ref rng, maxActions);
            return new(r.Status switch { RolloutStatus.Victory => PolicyOutcome.Victory,
                RolloutStatus.Defeat => PolicyOutcome.Defeat, _ => PolicyOutcome.ActionLimit },
                r.Fitness, r.RemainingHp, r.Actions, r.Turns, 0, 0, 0, 0, 0, TimeSpan.Zero, clock.Elapsed);
        }
        var state = root.Clone();
        var search = new MonteCarloTreeSearch(simulator);
        var limits = new MctsLimits(iterations);
        int actions = 0, searches = 0, incomplete = 0, budgetStops = 0;
        long searchActions = 0, completed = 0;
        TimeSpan searchTime = TimeSpan.Zero;
        while (state.Outcome == CombatOutcome.Ongoing)
        {
            if (actions == maxActions) return Finish(PolicyOutcome.ActionLimit, null);
            ulong decisionSeed = ((ulong)rng.NextUInt() << 32) | rng.NextUInt();
            var r = search.Search(new(state, limits, evaluator, decisionSeed));
            searches++; searchActions += r.Actions; completed += r.CompletedIterations;
            searchTime += r.Elapsed;
            if (r.IncompleteIterations != 0) incomplete++;
            if (r.StopReason != MctsStopReason.IterationLimit) budgetStops++;
            if (r.Recommendation is not CombatAction action) return Finish(PolicyOutcome.MissingRecommendation, null);
            simulator.ApplyAction(state, action);
            actions++;
        }
        return Finish(state.Outcome == CombatOutcome.Victory ? PolicyOutcome.Victory : PolicyOutcome.Defeat,
            evaluator.Evaluate(state, maxHp));

        PolicyCombatResult Finish(PolicyOutcome outcome, double? fitness) => new(outcome, fitness,
            state.Creature(state.PlayerId).Hp, actions, state.Turn - root.Turn, searches, searchActions,
            completed, incomplete, budgetStops, searchTime, clock.Elapsed);
    }
}
