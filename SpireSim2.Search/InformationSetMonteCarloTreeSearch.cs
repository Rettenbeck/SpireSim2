using System.Diagnostics;
using SpireSim2.Core;

namespace SpireSim2.Search;

public sealed record InformationSearchRequest(CombatObservation Root, MctsLimits Limits,
    ITerminalEvaluator Evaluator, ulong Seed = 123, bool RecommendByMean = false);

// Root sampling, action edges and observation branches. No merging across histories.
public sealed partial class InformationSetMonteCarloTreeSearch(CombatSimulator simulator)
{
    private sealed class Edge(CombatAction action)
    {
        public readonly CombatAction Action = action;
        public int Visits;
        public double Sum;
        public readonly Dictionary<string, Node> Outcomes = new(StringComparer.Ordinal);
    }
    private sealed class Node(CombatAction[] actions)
    {
        public readonly Edge[] Edges = actions.Select(a => new Edge(a)).ToArray();
        public int Visits;
    }

    public MctsResult Search(InformationSearchRequest request, CancellationToken cancellationToken = default)
        => SearchCore(request, cancellationToken, null);

    public InformationSearchDiagnostics SearchWithDiagnostics(InformationSearchRequest request,
        bool inspectCardIdentity = false, CancellationToken cancellationToken = default)
    {
        var diagnostics = new DiagnosticsCollector(inspectCardIdentity);
        SearchCore(request, cancellationToken, diagnostics);
        return diagnostics.Report!;
    }

    private MctsResult SearchCore(InformationSearchRequest request, CancellationToken cancellationToken,
        DiagnosticsCollector? diagnostics)
    {
        var l = request.Limits;
        if (l.Iterations < 0 || l.MaxActions < 0 || l.MaxTrajectoryActions < 0 || l.TimeLimit < TimeSpan.Zero ||
            !double.IsFinite(l.Exploration) || l.Exploration < 0) throw new ArgumentOutOfRangeException(nameof(request));
        var clock = Stopwatch.StartNew();
        var root = new Node(request.Root.LegalActions.ToArray());
        var worldRng = new Pcg32(request.Seed, 41);
        var rng = new Pcg32(request.Seed, 43);
        var rollout = new RandomRollout(simulator);
        var path = new List<(Node Node, Edge Edge)>();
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
            var s = request.Root.Sample(((ulong)worldRng.NextUInt() << 32) | worldRng.NextUInt());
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
                // Unsupported suspended contexts are never keyed; use the unchanged random policy.
                if (InformationKey.Supports(s))
                {
                    start = diagnostics == null ? 0 : Stopwatch.GetTimestamp();
                    string key = InformationKey.Create(s);
                    if (diagnostics != null)
                    {
                        diagnostics.KeyTicks += Stopwatch.GetTimestamp() - start;
                        diagnostics.KeyCalls++;
                        diagnostics.KeyCharacters += key.Length;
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
                    edge.Outcomes.Add(key, new Node(legal)); nodes++;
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

    private static Edge Select(Node node, double exploration, ref Pcg32 rng)
    {
        Edge? best = null;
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
