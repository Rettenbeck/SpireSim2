using System.Diagnostics;
using SpireSim2.Core;

namespace SpireSim2.Search;

public sealed record MctsLimits(int Iterations = 600, long MaxActions = 1_000_000,
    int MaxTrajectoryActions = 512, TimeSpan? TimeLimit = null, double Exploration = 1.4142135623730951);
public sealed record MctsRequest(CombatState Root, MctsLimits Limits, ITerminalEvaluator Evaluator, ulong Seed = 123, bool CaptureBest = false, bool RandomTies = false);
public enum MctsStopReason { IterationLimit, ActionBudget, TrajectoryLimit, TimeLimit, Cancelled, TerminalRoot }
public readonly record struct MctsActionStatistics(CombatAction Action, int Visits, double? MeanFitness);
public sealed record MctsResult(CombatAction? Recommendation, double? MeanFitness,
    MctsActionStatistics[] RootActions, int CompletedIterations, int IncompleteIterations,
    int Nodes, long Actions, int Wins, int Losses, MctsStopReason StopReason, TimeSpan Elapsed)
{
    public double? BestFitness { get; init; }
    public CombatAction[] BestPath { get; init; } = [];
}

// Perfect information only. One node per deterministic action history, no transpositions.
// Local tree/workspaces per call; no mutable state retained between calls.
public sealed class MonteCarloTreeSearch(CombatSimulator simulator)
{
    private struct Node
    {
        public CombatAction Action;
        public int Parent, FirstChild, ChildCount, Visits;
        public double Sum;
    }

    public MctsResult Search(MctsRequest request, CancellationToken cancellationToken = default)
        => SearchCore(request, cancellationToken, null);

    // Explicit opt-in; default Search and other algorithms use Uniform.
    public MctsResult SearchWithRolloutStrategy(MctsRequest request, RolloutStrategy strategy,
        CancellationToken cancellationToken = default)
        => SearchCore(request, cancellationToken, null, strategy);

    // Vary only the voluntary EndTurn bias. Weight 1 is Uniform; weight 4
    // is the unchanged 6.3b.1 Weighted policy. Positive integer weights only.
    public MctsResult SearchWithRolloutWeight(MctsRequest request, int cardActionWeight,
        CancellationToken cancellationToken = default)
        => SearchCore(request, cancellationToken, null,
            RolloutActionSelection.StrategyForWeight(cardActionWeight), cardActionWeight);

    public MctsTranspositionReport SearchWithTranspositions(MctsRequest request,
        int maxEntries = 100_000, CancellationToken cancellationToken = default)
        => new TranspositionMonteCarloTreeSearch(simulator).Search(request, maxEntries, cancellationToken);

    public MctsExactStateReport SearchWithExactStateDiagnostics(MctsRequest request,
        int maxTrackedNodes = 100_000, CancellationToken cancellationToken = default)
    {
        var diagnostics = new ExactStateDiagnosticsCollector(maxTrackedNodes);
        var result = SearchCore(request, cancellationToken, diagnostics);
        return new(result, diagnostics.Report());
    }

    private MctsResult SearchCore(MctsRequest request, CancellationToken cancellationToken,
        ExactStateDiagnosticsCollector? diagnostics, RolloutStrategy strategy = RolloutStrategy.Uniform,
        int cardActionWeight = RolloutActionSelection.ReferenceWeight)
    {
        var limits = request.Limits;
        if (limits.Iterations < 0 || limits.MaxActions < 0 || limits.MaxTrajectoryActions < 0 ||
            limits.TimeLimit < TimeSpan.Zero || !double.IsFinite(limits.Exploration) || limits.Exploration < 0)
            throw new ArgumentOutOfRangeException(nameof(request));
        var root = request.Root;
        if (!root.IsAlive(root.PlayerId) || root.Creature(root.PlayerId).MaxHp <= 0)
            throw new ArgumentException("Valid player required");
        int maxHp = root.Creature(root.PlayerId).MaxHp;
        var clock = Stopwatch.StartNew();
        var nodes = new List<Node> { new() { Parent = -1 } };
        var working = new CombatState();
        var rollout = new RandomRollout(simulator, strategy, cardActionWeight);
        var buffer = new CombatAction[32];
        var rng = new Pcg32(request.Seed, 17);
        var trace = request.CaptureBest ? new List<CombatAction>() : null;
        double? bestFitness = null;
        CombatAction[] bestPath = [];
        long actions = 0;
        int completed = 0, incomplete = 0, wins = 0, losses = 0;
        var reason = MctsStopReason.IterationLimit;
        using var timer = limits.TimeLimit.HasValue ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken) : null;
        // CancelAfter has a platform-dependent maximum delay; use a bounded timer only when representable.
        if (timer != null && limits.TimeLimit!.Value.TotalMilliseconds <= int.MaxValue)
            timer.CancelAfter(limits.TimeLimit.Value);
        var token = timer?.Token ?? cancellationToken;
        MctsStopReason? Stop() => cancellationToken.IsCancellationRequested ? MctsStopReason.Cancelled :
            (limits.TimeLimit is TimeSpan t && clock.Elapsed >= t) || token.IsCancellationRequested ? MctsStopReason.TimeLimit : null;
        double Evaluate(CombatState s)
        {
            double value = request.Evaluator.Evaluate(s, maxHp);
            if (!double.IsFinite(value) || value < -1 || value > 1)
                throw new InvalidOperationException("UCT evaluator must return finite fitness in [-1,1]");
            return value;
        }
        diagnostics?.ObserveTreeNode(0, root, 0);
        if (root.Outcome != CombatOutcome.Ongoing)
            return new(null, Evaluate(root), [], 0, 0, 1, 0, 0, 0, MctsStopReason.TerminalRoot, clock.Elapsed) { BestFitness = request.CaptureBest ? Evaluate(root) : null };

        void Expand(int index)
        {
            int count = simulator.GetLegalActions(working, buffer);
            if (count == 0) throw new InvalidOperationException("Ongoing state has no legal decisions");
            if (count > buffer.Length)
            {
                buffer = new CombatAction[count];
                simulator.GetLegalActions(working, buffer);
            }
            var parent = nodes[index];
            parent.FirstChild = nodes.Count; parent.ChildCount = count;
            nodes[index] = parent;
            for (int i = 0; i < count; i++) nodes.Add(new Node { Action = buffer[i], Parent = index });
        }
        int Select(int index)
        {
            var parent = nodes[index];
            int chosen = -1, unseen = 0, ties = 0;
            double best = double.NegativeInfinity;
            for (int i = parent.FirstChild; i < parent.FirstChild + parent.ChildCount; i++)
            {
                var child = nodes[i];
                if (child.Visits == 0)
                {
                    if (rng.NextInt(++unseen) == 0) chosen = i;
                }
                else if (unseen == 0)
                {
                    double uct = child.Sum / child.Visits + limits.Exploration * Math.Sqrt(Math.Log(parent.Visits) / child.Visits);
                    if (uct > best) { best = uct; chosen = i; ties = 1; }
                    else if (request.RandomTies && uct == best && rng.NextInt(++ties) == 0) chosen = i;
                }
            }
            return chosen;
        }
        while (completed < limits.Iterations)
        {
            var stop = Stop();
            if (stop.HasValue) { reason = stop.Value; break; }
            if (actions >= limits.MaxActions) { reason = MctsStopReason.ActionBudget; break; }
            working.CopyFrom(root);
            trace?.Clear();
            int index = 0, depth = 0;
            double? fitness = null;
            bool victory = false;
            while (true)
            {
                if (working.Outcome != CombatOutcome.Ongoing)
                {
                    fitness = Evaluate(working); victory = working.Outcome == CombatOutcome.Victory; break;
                }
                stop = Stop();
                if (stop.HasValue) { reason = stop.Value; break; }
                if (actions >= limits.MaxActions) { reason = MctsStopReason.ActionBudget; break; }
                if (depth >= limits.MaxTrajectoryActions) { reason = MctsStopReason.TrajectoryLimit; break; }
                if (index != 0 && nodes[index].Visits == 0)
                {
                    int remaining = (int)Math.Min(limits.MaxActions - actions, limits.MaxTrajectoryActions - depth);
                    var r = rollout.Run(working, request.Evaluator, maxHp, ref rng, remaining, token, trace);
                    actions += r.Actions;
                    if (r.Fitness.HasValue)
                    {
                        if (r.Fitness.Value < -1 || r.Fitness.Value > 1) throw new InvalidOperationException("UCT evaluator must return fitness in [-1,1]");
                        fitness = r.Fitness; victory = r.Status == RolloutStatus.Victory;
                    }
                    else reason = Stop() ?? (actions >= limits.MaxActions ? MctsStopReason.ActionBudget : MctsStopReason.TrajectoryLimit);
                    break;
                }
                if (nodes[index].ChildCount == 0) Expand(index);
                index = Select(index);
                simulator.ApplyAction(working, nodes[index].Action);
                trace?.Add(nodes[index].Action);
                actions++; depth++;
                diagnostics?.ObserveTreeNode(index, working, depth);
            }
            // Stop on the first incomplete sample; never fabricate a reward or repeatedly select an unvisited cutoff.
            if (!fitness.HasValue) { incomplete++; break; }
            if (trace != null && (!bestFitness.HasValue || fitness.Value > bestFitness.Value))
            { bestFitness = fitness; bestPath = trace.ToArray(); }
            for (int i = index; i >= 0; i = nodes[i].Parent)
            {
                var node = nodes[i]; node.Visits++; node.Sum += fitness.Value; nodes[i] = node;
            }
            completed++;
            if (victory) wins++; else losses++;
        }
        var rootNode = nodes[0];
        var stats = new MctsActionStatistics[rootNode.ChildCount];
        int bestIndex = -1, rootTies = 0;
        for (int i = 0; i < stats.Length; i++)
        {
            var child = nodes[rootNode.FirstChild + i];
            stats[i] = new(child.Action, child.Visits, child.Visits == 0 ? null : child.Sum / child.Visits);
            if (child.Visits > 0 && (bestIndex < 0 || child.Visits > stats[bestIndex].Visits)) { bestIndex = i; rootTies = 1; }
            else if (request.RandomTies && child.Visits > 0 && child.Visits == stats[bestIndex].Visits && rng.NextInt(++rootTies) == 0) bestIndex = i;
        }
        return new(bestIndex < 0 ? null : stats[bestIndex].Action,
            bestIndex < 0 ? null : stats[bestIndex].MeanFitness, stats, completed, incomplete,
            nodes.Count, actions, wins, losses, reason, clock.Elapsed) { BestFitness = bestFitness, BestPath = bestPath };
    }
}
