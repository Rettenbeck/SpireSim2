using System.Diagnostics;
using SpireSim2.Core;

namespace SpireSim2.Search;

public enum EvaluationMode { Random, PerfectVisits, PerfectIncumbent, Visits, WorldMean, InformationVisits, InformationMean }
public sealed record PimcPolicyResult(PolicyOutcome Outcome, double? Fitness, int Hp, int Actions, int Turns,
    int Searches, int PendingSearches, long WorldsSearched, long CompleteWorlds, long CompletedIterations,
    long SearchActions, int MissingCoverage, TimeSpan SearchTime, TimeSpan Elapsed)
{
    public int BudgetStops { get; init; }
    public long InformationNodes { get; init; }
}

/// <summary>Restricted evaluation harness. PIMC sees only a fresh observation, not the actual world.
/// No automatic knowledge history; benchmark deck has no known-position effects.</summary>
public sealed class PimcPolicyEvaluation(CombatSimulator simulator)
{
    public PimcPolicyResult Run(CombatState root, EvaluationMode mode, int worlds, int iterations,
        ulong seed, int maxActions = 512)
    {
        if (!Enum.IsDefined(mode) || worlds <= 0 || iterations < 0 || maxActions < 0)
            throw new ArgumentOutOfRangeException();
        var clock = Stopwatch.StartNew(); var eval = new HpEvaluator();
        int maxHp = root.Creature(root.PlayerId).MaxHp;
        var state = root.Clone(); var rng = new Pcg32(seed, 17);
        var pimc = new PimcSearch(simulator); var mcts = new MonteCarloTreeSearch(simulator);
        var information = new InformationSetMonteCarloTreeSearch(simulator);
        if ((mode is EvaluationMode.InformationVisits or EvaluationMode.InformationMean) && worlds != 1)
            throw new ArgumentException("Information search uses one shared tree.", nameof(worlds));
        int budgetStops = 0; long informationNodes = 0;
        var limits = new MctsLimits(iterations, MaxActions: 512L * iterations);
        int actions = 0, searches = 0, pending = 0, missing = 0;
        long sampled = 0, complete = 0, completed = 0, searchActions = 0;
        TimeSpan searchTime = TimeSpan.Zero;
        var plan = new Queue<CombatAction>(); double? incumbent = null;
        while (state.Outcome == CombatOutcome.Ongoing)
        {
            if (actions == maxActions) return Finish(PolicyOutcome.ActionLimit, null);
            CombatAction? chosen;
            if (mode == EvaluationMode.Random)
            {
                var legal = new CombatAction[simulator.GetLegalActions(state, Span<CombatAction>.Empty)];
                simulator.GetLegalActions(state, legal);
                chosen = legal.Length == 0 ? null : legal[rng.NextInt(legal.Length)];
            }
            else
            {
                ulong decisionSeed = ((ulong)rng.NextUInt() << 32) | rng.NextUInt();
                searches++; if (state.PendingDecision.Type != DecisionType.None) pending++;
                var start = Stopwatch.GetTimestamp();
                if (mode is EvaluationMode.Visits or EvaluationMode.WorldMean)
                {
                    var obs = new CombatObservation(simulator, state);
                    var r = pimc.Search(new(obs, worlds, limits, eval, decisionSeed,
                        mode == EvaluationMode.Visits ? PimcAggregation.Visits : PimcAggregation.WorldMean));
                    if (r.CompleteWorlds != worlds) budgetStops++;
                    sampled += r.WorldsSearched; complete += r.CompleteWorlds;
                    completed += r.CompletedIterations; searchActions += r.Actions;
                    if (r.RootActions.Any(a => a.SampledWorlds != worlds)) missing++;
                    chosen = r.Recommendation;
                }
                else if (mode is EvaluationMode.InformationVisits or EvaluationMode.InformationMean)
                {
                    var obs = new CombatObservation(simulator, state);
                    var r = information.Search(new(obs, limits, eval, decisionSeed,
                        RecommendByMean: mode == EvaluationMode.InformationMean));
                    sampled += r.CompletedIterations + r.IncompleteIterations;
                    complete += r.CompletedIterations;
                    completed += r.CompletedIterations; searchActions += r.Actions;
                    informationNodes += r.Nodes;
                    if (r.StopReason != MctsStopReason.IterationLimit) budgetStops++;
                    if (r.RootActions.Any(a => a.Visits == 0)) missing++;
                    chosen = r.Recommendation;
                }
                else
                {
                    var r = mcts.Search(new(state, limits, eval, decisionSeed,
                        CaptureBest: mode == EvaluationMode.PerfectIncumbent, RandomTies: true));
                    if (r.StopReason != MctsStopReason.IterationLimit) budgetStops++;
                    sampled++; if (r.StopReason == MctsStopReason.IterationLimit) complete++;
                    completed += r.CompletedIterations; searchActions += r.Actions;
                    chosen = r.Recommendation;
                    if (mode == EvaluationMode.PerfectIncumbent)
                    {
                        if (r.BestFitness is double best && (!incumbent.HasValue || best > incumbent.Value))
                        { incumbent = best; plan = new Queue<CombatAction>(r.BestPath); }
                        if (plan.Count > 0) chosen = plan.Dequeue();
                    }
                }
                searchTime += Stopwatch.GetElapsedTime(start);
            }
            if (chosen is not CombatAction action) return Finish(PolicyOutcome.MissingRecommendation, null);
            simulator.ApplyAction(state, action); actions++;
        }
        return Finish(state.Outcome == CombatOutcome.Victory ? PolicyOutcome.Victory : PolicyOutcome.Defeat,
            eval.Evaluate(state, maxHp));
        PimcPolicyResult Finish(PolicyOutcome outcome, double? fitness) => new(outcome, fitness,
            state.Creature(state.PlayerId).Hp, actions, state.Turn-root.Turn, searches, pending,
            sampled, complete, completed, searchActions, missing, searchTime, clock.Elapsed) { BudgetStops = budgetStops, InformationNodes = informationNodes };
    }
}
