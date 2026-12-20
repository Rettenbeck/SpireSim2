using System.Diagnostics;
using SpireSim2.Core;

namespace SpireSim2.Search;

public enum InformationKeyMode { Compact, ReferenceString }
public enum WorldSamplingMode { Reusable, FreshClone }

public sealed record InformationSearchRequest(CombatObservation Root, MctsLimits Limits,
    ITerminalEvaluator Evaluator, ulong Seed = 123, bool RecommendByMean = false)
{
    public int RolloutWeight { get; init; } = 1;
    public InformationKeyMode KeyMode { get; init; } = InformationKeyMode.Compact;
    public WorldSamplingMode SamplingMode { get; init; } = WorldSamplingMode.Reusable;
}

// Root sampling, action edges and observation branches. No merging across histories.
public sealed partial class InformationSetMonteCarloTreeSearch(CombatSimulator simulator)
{
    private sealed class Edge<TKey>(CombatAction action) where TKey : notnull
    {
        public readonly CombatAction Action = action;
        public int Visits;
        public double Sum;
        public readonly Dictionary<TKey, Node<TKey>> Outcomes = new();
    }
    private sealed class Node<TKey>(CombatAction[] actions) where TKey : notnull
    {
        public readonly Edge<TKey>[] Edges = actions.Select(a => new Edge<TKey>(a)).ToArray();
        public int Visits;
    }

    // Constrained struct factories: one shared traversal, no alternate-key
    // allocations or runtime mode switch in the action loop.
    private interface IKeyFactory<TKey> where TKey : notnull
    {
        TKey Probe(CombatState state);
        TKey Persist(TKey key);
        int Length(TKey key);
    }
    private readonly struct ReferenceFactory : IKeyFactory<string>
    {
        public string Probe(CombatState state) => InformationKey.Create(state);
        public string Persist(string key) => key;
        public int Length(string key) => key.Length;
    }
    private readonly struct CompactFactory(CompactInformationKeyBuffer buffer) : IKeyFactory<CompactInformationKey>
    {
        public CompactInformationKey Probe(CombatState state) => buffer.CreateProbe(state);
        public CompactInformationKey Persist(CompactInformationKey key) => key.Freeze();
        public int Length(CompactInformationKey key) => key.Length;
    }

    public MctsResult Search(InformationSearchRequest request, CancellationToken cancellationToken = default)
        => request.KeyMode switch
        {
            InformationKeyMode.Compact => SearchCore<CompactInformationKey, CompactFactory>(
                request, cancellationToken, null, new(new CompactInformationKeyBuffer())),
            InformationKeyMode.ReferenceString => SearchCore<string, ReferenceFactory>(request, cancellationToken, null, new()),
            _ => throw new ArgumentOutOfRangeException(nameof(request))
        };

    public InformationSearchDiagnostics SearchWithDiagnostics(InformationSearchRequest request,
        bool inspectCardIdentity = false, CancellationToken cancellationToken = default)
    {
        if (request.KeyMode == InformationKeyMode.Compact)
        {
            var d = new DiagnosticsCollector<CompactInformationKey>(inspectCardIdentity, request.KeyMode, request.SamplingMode);
            SearchCore<CompactInformationKey, CompactFactory>(request, cancellationToken, d, new(new CompactInformationKeyBuffer()));
            return d.Report!;
        }
        if (request.KeyMode == InformationKeyMode.ReferenceString)
        {
            var d = new DiagnosticsCollector<string>(inspectCardIdentity, request.KeyMode, request.SamplingMode);
            SearchCore<string, ReferenceFactory>(request, cancellationToken, d, new());
            return d.Report!;
        }
        throw new ArgumentOutOfRangeException(nameof(request));
    }

    private MctsResult SearchCore<TKey, TFactory>(InformationSearchRequest request, CancellationToken cancellationToken,
        DiagnosticsCollector<TKey>? diagnostics, TFactory keys)
        where TKey : notnull
        where TFactory : struct, IKeyFactory<TKey>
    {
        RolloutActionSelection.ValidateWeight(request.RolloutWeight);
        var l = request.Limits;
        if (l.Iterations < 0 || l.MaxActions < 0 || l.MaxTrajectoryActions < 0 || l.TimeLimit < TimeSpan.Zero ||
            !double.IsFinite(l.Exploration) || l.Exploration < 0 ||
            !Enum.IsDefined(request.SamplingMode)) throw new ArgumentOutOfRangeException(nameof(request));
        var clock = Stopwatch.StartNew();
        var root = new Node<TKey>(request.Root.LegalActions.ToArray());
        var worldRng = new Pcg32(request.Seed, 41);
        var rng = new Pcg32(request.Seed, 43);
        var rollout = new RandomRollout(simulator, request.RolloutWeight);
        // Only this search call owns the borrowed world; no tree node retains it.
        var sampler = request.SamplingMode == WorldSamplingMode.Reusable ? new WorldSamplingWorkspace() : null;
        var path = new List<(Node<TKey> Node, Edge<TKey> Edge)>();
        int nodes = 1, completed = 0, incomplete = 0, wins = 0, losses = 0;
        long actions = 0;
        var reason = MctsStopReason.IterationLimit;
        using var timer = l.TimeLimit.HasValue ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken) : null;
        if (timer != null && l.TimeLimit!.Value.TotalMilliseconds <= int.MaxValue) timer.CancelAfter(l.TimeLimit.Value);
        var token = timer?.Token ?? cancellationToken;
        MctsStopReason? Stop() => cancellationToken.IsCancellationRequested ? MctsStopReason.Cancelled :
            (l.TimeLimit is TimeSpan t && clock.Elapsed >= t) || token.IsCancellationRequested ? MctsStopReason.TimeLimit : null;
        while (completed < l.Iterations)
        {
            var stop = Stop();
            if (stop.HasValue) { reason = stop.Value; break; }
            if (actions >= l.MaxActions) { reason = MctsStopReason.ActionBudget; break; }
            long start = diagnostics == null ? 0 : Stopwatch.GetTimestamp();
            ulong worldSeed = ((ulong)worldRng.NextUInt() << 32) | worldRng.NextUInt();
            var s = sampler == null ? request.Root.Sample(worldSeed) : sampler.Sample(request.Root, worldSeed);
            if (diagnostics != null) { diagnostics.Samples++; diagnostics.SampleTicks += Stopwatch.GetTimestamp() - start; }
            int maxHp = s.Creature(s.PlayerId).MaxHp;
            var node = root;
            path.Clear();
            int depth = 0;
            double? fitness = null;
            bool victory = false;
            while (true)
            {
                if (s.Outcome != CombatOutcome.Ongoing)
                { fitness = request.Evaluator.Evaluate(s, maxHp); victory = s.Outcome == CombatOutcome.Victory; break; }
                stop = Stop();
                if (stop.HasValue) { reason = stop.Value; break; }
                if (actions >= l.MaxActions) { reason = MctsStopReason.ActionBudget; break; }
                if (depth >= l.MaxTrajectoryActions) { reason = MctsStopReason.TrajectoryLimit; break; }
                start = diagnostics == null ? 0 : Stopwatch.GetTimestamp();
                var edge = Select(node, l.Exploration, ref rng);
                path.Add((node, edge));
                simulator.ApplyAction(s, edge.Action); actions++; depth++;
                if (diagnostics != null)
                {
                    diagnostics.TreeActionTicks += Stopwatch.GetTimestamp() - start;
                    diagnostics.TreeActions++;
                    diagnostics.MaxTreeDepth = Math.Max(diagnostics.MaxTreeDepth, depth);
                }
                if (s.Outcome != CombatOutcome.Ongoing)
                {
                    if (diagnostics != null) diagnostics.TerminalTransitions++;
                    continue;
                }
                // Unsupported suspended contexts are never keyed; use only the configured legal-action rollout policy.
                if (InformationKey.Supports(s))
                {
                    start = diagnostics == null ? 0 : Stopwatch.GetTimestamp();
                    TKey key = keys.Probe(s);
                    if (diagnostics != null)
                    {
                        diagnostics.KeyTicks += Stopwatch.GetTimestamp() - start;
                        diagnostics.KeyCalls++;
                        diagnostics.KeyElements += keys.Length(key);
                        start = Stopwatch.GetTimestamp();
                    }
                    bool hit = edge.Outcomes.TryGetValue(key, out var next);
                    if (diagnostics != null)
                    {
                        diagnostics.LookupTicks += Stopwatch.GetTimestamp() - start;
                        if (hit) diagnostics.KeyHits++; else diagnostics.KeyMisses++;
                    }
                    if (hit) { node = next!; continue; }
                    start = diagnostics == null ? 0 : Stopwatch.GetTimestamp();
                    int count = simulator.GetLegalActions(s, Span<CombatAction>.Empty);
                    var legal = new CombatAction[count]; simulator.GetLegalActions(s, legal);
                    // Only an independently owned key may enter the dictionary.
                    edge.Outcomes.Add(keys.Persist(key), new Node<TKey>(legal)); nodes++;
                    if (diagnostics != null)
                    {
                        diagnostics.ExpansionTicks += Stopwatch.GetTimestamp() - start;
                        diagnostics.ObserveNewOutcome(edge, s);
                    }
                }
                else if (diagnostics != null) diagnostics.UnsupportedTransitions++;
                int remaining = (int)Math.Min(l.MaxActions - actions, l.MaxTrajectoryActions - depth);
                start = diagnostics == null ? 0 : Stopwatch.GetTimestamp();
                var r = rollout.Run(s, request.Evaluator, maxHp, ref rng, remaining, token);
                if (diagnostics != null)
                {
                    diagnostics.RolloutTicks += Stopwatch.GetTimestamp() - start;
                    diagnostics.RolloutCalls++;
                    diagnostics.RolloutActions += r.Actions;
                }
                actions += r.Actions; fitness = r.Fitness; victory = r.Status == RolloutStatus.Victory;
                if (!fitness.HasValue) reason = Stop() ?? (actions >= l.MaxActions ? MctsStopReason.ActionBudget : MctsStopReason.TrajectoryLimit);
                break;
            }
            if (!fitness.HasValue) { incomplete++; break; }
            if (!double.IsFinite(fitness.Value) || fitness.Value < -1 || fitness.Value > 1)
                throw new InvalidOperationException("UCT evaluator must return finite fitness in [-1,1]");
            foreach (var (parent, edge) in path) { parent.Visits++; edge.Visits++; edge.Sum += fitness.Value; }
            completed++; if (victory) wins++; else losses++;
        }
        var stats = root.Edges.Select(e => new MctsActionStatistics(e.Action, e.Visits, e.Visits == 0 ? null : e.Sum / e.Visits)).ToArray();
        int best = -1, ties = 0;
        double score = double.NegativeInfinity;
        for (int i = 0; i < stats.Length; i++)
        {
            if (stats[i].Visits == 0) continue;
            double value = request.RecommendByMean ? stats[i].MeanFitness!.Value : stats[i].Visits;
            if (value > score) { score = value; best = i; ties = 1; }
            else if (value == score && rng.NextInt(++ties) == 0) best = i;
        }
        var result = new MctsResult(best < 0 ? null : stats[best].Action, best < 0 ? null : stats[best].MeanFitness,
            stats, completed, incomplete, nodes, actions, wins, losses, reason, clock.Elapsed);
        diagnostics?.Finish(root, result);
        return result;
    }

    private static Edge<TKey> Select<TKey>(Node<TKey> node, double exploration, ref Pcg32 rng) where TKey : notnull
    {
        Edge<TKey>? best = null;
        int ties = 0;
        double score = double.NegativeInfinity;
        foreach (var e in node.Edges)
        {
            double value = e.Visits == 0 ? double.PositiveInfinity :
                e.Sum / e.Visits + exploration * Math.Sqrt(Math.Log(node.Visits) / e.Visits);
            if (value > score) { score = value; best = e; ties = 1; }
            else if (value == score && rng.NextInt(++ties) == 0) best = e;
        }
        return best ?? throw new InvalidOperationException("No legal action");
    }
}
