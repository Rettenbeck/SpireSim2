using SpireSim2.Core;
using System.Diagnostics;

namespace SpireSim2.Search;

public enum PimcAggregation { Visits, WorldMean }
public sealed record PimcRequest(CombatObservation Observation, int Worlds, MctsLimits Limits,
    ITerminalEvaluator Evaluator, ulong Seed = 123, PimcAggregation Aggregation = PimcAggregation.Visits,
    bool RandomTies = true);
public readonly record struct PimcActionStatistics(CombatAction Action, long Visits, int SampledWorlds, double? MeanFitness);
public sealed record PimcResult(CombatAction? Recommendation, PimcActionStatistics[] RootActions,
    int WorldsSearched, int CompleteWorlds, long CompletedIterations, long Actions, bool Cancelled, TimeSpan Elapsed);

/// <summary>Independent determinizations; no shared tree or claim of strategy-fusion safety.</summary>
public sealed class PimcSearch(CombatSimulator simulator)
{
    public PimcResult Search(PimcRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Worlds <= 0 || !Enum.IsDefined(request.Aggregation)) throw new ArgumentOutOfRangeException(nameof(request));
        var limits = request.Limits;
        if (limits.Iterations < 0 || limits.MaxActions < 0 || limits.MaxTrajectoryActions < 0 ||
            limits.TimeLimit < TimeSpan.Zero || !double.IsFinite(limits.Exploration) || limits.Exploration < 0)
            throw new ArgumentOutOfRangeException(nameof(request));
        var clock = Stopwatch.StartNew();
        var legal = request.Observation.LegalActions.ToArray();
        var index = legal.Select((action, i) => (action, i)).ToDictionary(x => x.action, x => x.i);
        var visits = new long[legal.Length]; var coverage = new int[legal.Length]; var sums = new double[legal.Length];
        var sampling = new Pcg32(request.Seed, 41); var searching = new Pcg32(request.Seed, 43); var ties = new Pcg32(request.Seed, 45);
        var mcts = new MonteCarloTreeSearch(simulator);
        int worlds = 0, complete = 0; long iterations = 0, actions = 0;
        for (int w = 0; w < request.Worlds && !cancellationToken.IsCancellationRequested; w++)
        {
            var state = request.Observation.Sample(((ulong)sampling.NextUInt() << 32) | sampling.NextUInt());
            var result = mcts.Search(new(state, limits, request.Evaluator,
                ((ulong)searching.NextUInt() << 32) | searching.NextUInt(), RandomTies: request.RandomTies), cancellationToken);
            worlds++; iterations += result.CompletedIterations; actions += result.Actions;
            if (result.StopReason == MctsStopReason.IterationLimit) complete++;
            foreach (var stat in result.RootActions)
            {
                int i = index[stat.Action]; visits[i] += stat.Visits;
                if (stat.MeanFitness is double mean) { coverage[i]++; sums[i] += mean; }
            }
        }
        var stats = new PimcActionStatistics[legal.Length];
        int best = -1, tieCount = 0; double bestScore = double.NegativeInfinity;
        // Mean comparison requires every action to have a sample in every requested world.
        // Do not compare means conditional on different subsets of worlds.
        bool comparable = worlds == request.Worlds && coverage.All(c => c == worlds);
        for (int i = 0; i < legal.Length; i++)
        {
            stats[i] = new(legal[i], visits[i], coverage[i], coverage[i] == 0 ? null : sums[i] / coverage[i]);
            if (visits[i] == 0 || (request.Aggregation == PimcAggregation.WorldMean && !comparable)) continue;
            double score = request.Aggregation == PimcAggregation.Visits ? visits[i] : sums[i] / coverage[i];
            if (score > bestScore) { best = i; bestScore = score; tieCount = 1; }
            else if (request.RandomTies && score == bestScore && ties.NextInt(++tieCount) == 0) best = i;
        }
        return new(best < 0 ? null : legal[best], stats, worlds, complete, iterations, actions,
            cancellationToken.IsCancellationRequested, clock.Elapsed);
    }
}
