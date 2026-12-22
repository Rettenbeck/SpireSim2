using SpireSim2.Core;
using SpireSim2.Search;

namespace SpireSim2.Workbench;

public enum CombatSearchMode
{
    InformationVisits, InformationMean, PimcWorldMean, PimcVisits,
    PerfectVisits, PerfectIncumbent
}

public sealed record CombatSearchOptions
{
    // Explicit Workbench presets; core search request defaults remain untouched.
    public CombatSearchMode Mode { get; init; } = CombatSearchMode.InformationVisits;
    public int Iterations { get; init; } = 6000;
    public int Worlds { get; init; } = 15;
    public int TimeLimitMilliseconds { get; init; } = 1000; // 0 = iteration/action caps only
    public int RolloutWeight { get; init; } = 16;
    public ulong Seed { get; init; } = 123; // independent of combat seed and all hidden streams
    public bool AllowVisitsFallback { get; init; }
    public long MaxActions { get; init; } = 1_000_000;
    public int MaxTrajectoryActions { get; init; } = 512;

    public bool IsPimc => Mode is CombatSearchMode.PimcWorldMean or CombatSearchMode.PimcVisits;
    public bool IsPrivileged => Mode is CombatSearchMode.PerfectVisits or CombatSearchMode.PerfectIncumbent;
    public int IterationsPerTree => IsPimc ? Iterations / Worlds : Iterations;
    public int PlannedIterations => IterationsPerTree * (IsPimc ? Worlds : 1);

    internal void Validate()
    {
        if (!Enum.IsDefined(Mode)) throw new ArgumentOutOfRangeException(nameof(Mode));
        if (Iterations is < 1 or > 1_000_000) throw new ArgumentOutOfRangeException(nameof(Iterations));
        if (Worlds is < 1 or > 100 || (IsPimc && Worlds > Iterations))
            throw new ArgumentOutOfRangeException(nameof(Worlds), "Use 1–100 worlds and at least one iteration per world.");
        if (TimeLimitMilliseconds is < 0 or > 120_000) throw new ArgumentOutOfRangeException(nameof(TimeLimitMilliseconds));
        if (RolloutWeight is < 1 or > 64) throw new ArgumentOutOfRangeException(nameof(RolloutWeight));
        if (MaxActions is < 1 or > 100_000_000 || (IsPimc && MaxActions < Worlds))
            throw new ArgumentOutOfRangeException(nameof(MaxActions));
        if (MaxTrajectoryActions is < 1 or > 4096) throw new ArgumentOutOfRangeException(nameof(MaxTrajectoryActions));
        if (AllowVisitsFallback && Mode != CombatSearchMode.PimcWorldMean)
            throw new ArgumentException("Visits fallback applies only to PIMC WorldMean.");
    }
}

public sealed record CombatSearchActionRow(CombatAction Action, string Label,
    long Visits, double? MeanFitness, int? SampledWorlds, bool Recommended);

/// <summary>Immutable presentation result; session provenance is not serialized or user-editable.</summary>
public sealed class CombatSearchReport
{
    internal object SessionKey { get; }
    internal object RequestKey { get; }
    public long Revision { get; }
    public CombatSearchOptions Options { get; }
    public CombatAction? Recommendation { get; }
    public IReadOnlyList<CombatSearchActionRow> RootActions { get; }
    public long CompletedIterations { get; }
    public long IncompleteIterations { get; }
    public long Actions { get; }
    public long Wins { get; }
    public long Losses { get; }
    public int? Nodes { get; }
    public int? WorldsSearched { get; }
    public int? CompleteWorlds { get; }
    public bool? AllWorldMeansComparable { get; }
    public bool UsedVisitsFallback { get; }
    public double? BestFitness { get; }
    public bool Cancelled { get; }
    public string StopReason { get; }
    public TimeSpan Elapsed { get; }

    internal CombatSearchReport(object sessionKey, object requestKey, long revision, CombatSearchOptions options,
        CombatAction? recommendation, CombatSearchActionRow[] rows,
        long iterations, long incomplete, long actions, long wins, long losses,
        int? nodes, int? worlds, int? completeWorlds, bool? comparable, bool fallback,
        double? bestFitness, bool cancelled, string stopReason, TimeSpan elapsed)
    {
        SessionKey = sessionKey;
        RequestKey = requestKey;
        Revision = revision;
        Options = options;
        Recommendation = recommendation;
        RootActions = Array.AsReadOnly(rows);
        CompletedIterations = iterations;
        IncompleteIterations = incomplete;
        Actions = actions;
        Wins = wins;
        Losses = losses;
        Nodes = nodes;
        WorldsSearched = worlds;
        CompleteWorlds = completeWorlds;
        AllWorldMeansComparable = comparable;
        UsedVisitsFallback = fallback;
        BestFitness = bestFitness;
        Cancelled = cancelled;
        StopReason = stopReason;
        Elapsed = elapsed;
    }
}

/// <summary>Detached input captured on the owner thread. Restricted requests store
/// only a sanitized observation; privileged requests own a full clone. Run creates
/// its own simulator/workspaces and never accesses the live session.</summary>
public sealed class PreparedCombatSearch
{
    private readonly SpireSim2.Core.GameData data;
    private readonly object sessionKey;
    private readonly object requestKey = new();
    private readonly long revision;
    private readonly CombatObservation? observation;
    private readonly CombatState? exactRoot;
    private readonly ActionView[] actions;
    public CombatSearchOptions Options { get; }

    internal PreparedCombatSearch(SpireSim2.Core.GameData data, CombatState source,
        object sessionKey, long revision, CombatSearchOptions options, ActionView[] actions)
    {
        this.data = data;
        this.sessionKey = sessionKey;
        this.revision = revision;
        Options = options;
        this.actions = actions;
        if (options.IsPrivileged)
            exactRoot = source.Clone();
        else
        {
            // No known positions inferred from the real draw order or reveal toggle.
            // Unsupported pending contexts must fail explicitly, never use perfect info.
            try { observation = new CombatObservation(new CombatSimulator(data), source); }
            catch (ArgumentException ex)
            {
                throw new InvalidOperationException("Restricted search is unavailable at this decision: " + ex.Message, ex);
            }
            if (!observation.LegalActions.SequenceEqual(actions.Select(a => a.Action).ToArray()))
                throw new InvalidOperationException("Restricted and actual legal actions differ; search refused.");
        }
    }

    internal bool Owns(CombatSearchReport report) => ReferenceEquals(requestKey, report.RequestKey);

    public CombatSearchReport Run(CancellationToken cancellationToken = default)
    {
        var options = Options;
        var sim = new CombatSimulator(data);
        var evaluator = new HpEvaluator();
        TimeSpan? time = options.TimeLimitMilliseconds == 0 ? null : TimeSpan.FromMilliseconds(options.TimeLimitMilliseconds);
        var limits = new MctsLimits(options.IterationsPerTree,
            options.MaxActions / (options.IsPimc ? options.Worlds : 1), options.MaxTrajectoryActions,
            options.IsPimc ? null : time);

        if (options.IsPimc)
        {
            var result = new PimcSearch(sim).Search(new PimcRequest(observation!, options.Worlds, limits,
                evaluator, options.Seed, options.Mode == CombatSearchMode.PimcWorldMean ? PimcAggregation.WorldMean : PimcAggregation.Visits)
            {
                RolloutWeight = options.RolloutWeight,
                TotalTimeLimit = time
            }, cancellationToken);
            bool cancelled = result.Cancelled || cancellationToken.IsCancellationRequested;
            bool comparable = result.WorldsSearched == options.Worlds &&
                result.RootActions.Length == actions.Length &&
                result.RootActions.All(r => r.SampledWorlds == options.Worlds);
            var (recommendation, fallback) = PimcRecommendation(result, options, cancelled);
            var stats = result.RootActions.ToDictionary(r => r.Action);
            var rows = actions.Select(a =>
            {
                var stat = stats.GetValueOrDefault(a.Action);
                return new CombatSearchActionRow(a.Action, a.Label, stat.Visits, stat.MeanFitness,
                    stat.SampledWorlds, recommendation == a.Action);
            }).ToArray();
            string reason = cancelled ? "Cancelled" : result.TotalTimeExpired ? "Total time limit" :
                result.CompleteWorlds == options.Worlds ? "Iteration limit" : "World/action/trajectory limits";
            return Report(recommendation, rows, result.CompletedIterations, result.IncompleteIterations,
                result.Actions, result.Wins, result.Losses, null, result.WorldsSearched, result.CompleteWorlds,
                comparable, fallback, null, cancelled, reason, result.Elapsed);
        }

        MctsResult tree;
        if (options.IsPrivileged)
        {
            var request = new MctsRequest(exactRoot!, limits, evaluator, options.Seed,
                CaptureBest: options.Mode == CombatSearchMode.PerfectIncumbent, RandomTies: true);
            var search = new MonteCarloTreeSearch(sim);
            tree = options.RolloutWeight == 1
                ? search.Search(request, cancellationToken)
                : search.SearchWithRolloutWeight(request, options.RolloutWeight, cancellationToken);
        }
        else
        {
            tree = new InformationSetMonteCarloTreeSearch(sim).Search(new InformationSearchRequest(observation!,
                limits, evaluator, options.Seed, RecommendByMean: options.Mode == CombatSearchMode.InformationMean)
            { RolloutWeight = options.RolloutWeight }, cancellationToken);
        }
        bool stopped = tree.StopReason == MctsStopReason.Cancelled || cancellationToken.IsCancellationRequested;
        CombatAction? chosen = stopped ? null : options.Mode == CombatSearchMode.PerfectIncumbent
            ? (tree.BestPath.Length > 0 ? tree.BestPath[0] : null)
            : tree.Recommendation;
        var treeStats = tree.RootActions.ToDictionary(r => r.Action);
        // Pre-cancel/no expansion in ordinary MCTS can return no root stats.
        // Still show every legal action with zero visits; never fabricate a mean.
        var treeRows = actions.Select(a =>
        {
            var stat = treeStats.GetValueOrDefault(a.Action);
            return new CombatSearchActionRow(a.Action, a.Label, stat.Visits, stat.MeanFitness,
                null, chosen == a.Action);
        }).ToArray();
        return Report(chosen, treeRows, tree.CompletedIterations, tree.IncompleteIterations,
            tree.Actions, tree.Wins, tree.Losses, tree.Nodes, null, null, null, false,
            tree.BestFitness, stopped, stopped ? "Cancelled" : tree.StopReason.ToString(), tree.Elapsed);
    }

    // Workbench-only opt-in. Strict WorldMean is untouched. Pooled visit counts
    // are not comparable per-world means; do not silently substitute them.
    internal static (CombatAction? Action, bool Fallback) PimcRecommendation(PimcResult result,
        CombatSearchOptions options, bool cancelled)
    {
        if (cancelled || result.Cancelled) return (null, false);
        if (result.Recommendation is CombatAction recommended) return (recommended, false);
        if (options.Mode != CombatSearchMode.PimcWorldMean || !options.AllowVisitsFallback ||
            result.RootActions.Length == 0 || result.RootActions.Any(r => r.Visits == 0 || r.SampledWorlds == 0))
            return (null, false);
        // At least one completed sample for EVERY root action; still approximate.
        // Stable first-in-root-order tie break, no extra search/time/RNG consumption.
        var best = result.RootActions.OrderByDescending(r => r.Visits).First();
        return (best.Action, true);
    }

    private CombatSearchReport Report(CombatAction? recommendation, CombatSearchActionRow[] rows,
        long iterations, long incomplete, long actionCount, long wins, long losses,
        int? nodes, int? worlds, int? completeWorlds, bool? comparable, bool fallback,
        double? bestFitness, bool cancelled, string reason, TimeSpan elapsed)
    {
        if (recommendation is CombatAction action && !rows.Any(r => r.Action == action && r.Visits > 0))
            throw new InvalidOperationException("Search returned an unsupported or unvisited root recommendation.");
        return new(sessionKey, requestKey, revision, Options, recommendation, rows, iterations, incomplete,
            actionCount, wins, losses, nodes, worlds, completeWorlds, comparable, fallback,
            bestFitness, cancelled, reason, elapsed);
    }
}
