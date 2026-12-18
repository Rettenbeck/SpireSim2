using System.Diagnostics;
using SpireSim2.Core;

namespace SpireSim2.Search;

// Experimental perfect-information MCTS with exact layered transpositions.
// Same rollout/evaluator, exploration, tie policy, limits and result semantics
// as MonteCarloTreeSearch except Nodes = reached graph state nodes. Deliberately
// separate from the unchanged tree reference and all information-set searches.
public sealed class TranspositionMonteCarloTreeSearch(CombatSimulator simulator)
{
    public MctsTranspositionReport Search(MctsRequest request, int maxEntries = 100_000,
        CancellationToken cancellationToken = default)
    {
        var limits = request.Limits;
        if (limits.Iterations < 0 || limits.MaxActions < 0 || limits.MaxTrajectoryActions < 0 ||
            limits.TimeLimit < TimeSpan.Zero || !double.IsFinite(limits.Exploration) || limits.Exploration < 0 ||
            maxEntries < 0)
            throw new ArgumentOutOfRangeException(nameof(request));
        var root = request.Root;
        if (!root.IsAlive(root.PlayerId) || root.Creature(root.PlayerId).MaxHp <= 0)
            throw new ArgumentException("Valid player required");
        int maxHp = root.Creature(root.PlayerId).MaxHp;
        var clock = Stopwatch.StartNew();
        var graph = new MctsTranspositionGraph(maxEntries);
        var working = new CombatState();
        var rollout = new RandomRollout(simulator);
        var buffer = new CombatAction[32];
        var path = new List<int>();
        var rng = new Pcg32(request.Seed, 17);
        var trace = request.CaptureBest ? new List<CombatAction>() : null;
        double? bestFitness = null;
        CombatAction[] bestPath = [];
        long actions = 0, treeActions = 0, rolloutActions = 0;
        int completed = 0, incomplete = 0, wins = 0, losses = 0, rolloutCalls = 0;
        var reason = MctsStopReason.IterationLimit;
        using var timer = limits.TimeLimit.HasValue ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken) : null;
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
        if (root.Outcome != CombatOutcome.Ongoing)
        {
            double value = Evaluate(root);
            var result = new MctsResult(null, value, [], 0, 0, 1, 0, 0, 0,
                MctsStopReason.TerminalRoot, clock.Elapsed) { BestFitness = request.CaptureBest ? value : null };
            return new(result, graph.Report(0, 0, 0));
        }

        void Expand(int index)
        {
            int count = simulator.GetLegalActions(working, buffer);
            if (count == 0) throw new InvalidOperationException("Ongoing state has no legal decisions");
            if (count > buffer.Length)
            {
                buffer = new CombatAction[count];
                simulator.GetLegalActions(working, buffer);
            }
            graph.Expand(index, buffer.AsSpan(0, count));
        }

        int Select(int index)
        {
            var parent = graph.GetNode(index);
            int chosen = -1, unseen = 0, ties = 0;
            double best = double.NegativeInfinity;
            for (int i = parent.FirstEdge; i < parent.FirstEdge + parent.EdgeCount; i++)
            {
                var edge = graph.GetEdge(i);
                if (edge.Visits == 0)
                {
                    if (rng.NextInt(++unseen) == 0) chosen = i;
                }
                else if (unseen == 0)
                {
                    // Local edge visits/value, shared parent visits. In particular
                    // never substitute the *target node's* visits for edge visits.
                    double uct = edge.Sum / edge.Visits + limits.Exploration * Math.Sqrt(Math.Log(parent.Visits) / edge.Visits);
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
            path.Clear();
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
                if (index != 0 && graph.GetNode(index).Visits == 0)
                {
                    int remaining = (int)Math.Min(limits.MaxActions - actions, limits.MaxTrajectoryActions - depth);
                    rolloutCalls++;
                    var r = rollout.Run(working, request.Evaluator, maxHp, ref rng, remaining, token, trace);
                    actions += r.Actions;
                    rolloutActions += r.Actions;
                    if (r.Fitness.HasValue)
                    {
                        if (r.Fitness.Value < -1 || r.Fitness.Value > 1)
                            throw new InvalidOperationException("UCT evaluator must return finite fitness in [-1,1]");
                        fitness = r.Fitness; victory = r.Status == RolloutStatus.Victory;
                    }
                    else reason = Stop() ?? (actions >= limits.MaxActions ? MctsStopReason.ActionBudget : MctsStopReason.TrajectoryLimit);
                    break;
                }
                if (graph.GetNode(index).EdgeCount == 0) Expand(index);
                int edge = Select(index);
                var action = graph.GetEdge(edge).Action;
                simulator.ApplyAction(working, action);
                trace?.Add(action);
                actions++; treeActions++; depth++;
                path.Add(edge);
                // If this edge finds a known, visited successor, the next loop
                // uses its learned outgoing policy instead of a fresh rollout.
                index = graph.Follow(index, edge, working);
            }
            if (!fitness.HasValue) { incomplete++; break; }
            if (trace != null && (!bestFitness.HasValue || fitness.Value > bestFitness.Value))
            { bestFitness = fitness; bestPath = trace.ToArray(); }
            graph.Backup(path, fitness.Value);
            completed++;
            if (victory) wins++; else losses++;
        }

        var rootNode = graph.GetNode(0);
        var stats = new MctsActionStatistics[rootNode.EdgeCount];
        int bestIndex = -1, rootTies = 0;
        for (int i = 0; i < stats.Length; i++)
        {
            var edge = graph.GetEdge(rootNode.FirstEdge + i);
            stats[i] = new(edge.Action, edge.Visits, edge.Visits == 0 ? null : edge.Sum / edge.Visits);
            if (edge.Visits > 0 && (bestIndex < 0 || edge.Visits > stats[bestIndex].Visits)) { bestIndex = i; rootTies = 1; }
            else if (request.RandomTies && edge.Visits > 0 && edge.Visits == stats[bestIndex].Visits && rng.NextInt(++rootTies) == 0) bestIndex = i;
        }
        var resultFinal = new MctsResult(bestIndex < 0 ? null : stats[bestIndex].Action,
            bestIndex < 0 ? null : stats[bestIndex].MeanFitness, stats, completed, incomplete,
            graph.NodeCount, actions, wins, losses, reason, clock.Elapsed) { BestFitness = bestFitness, BestPath = bestPath };
        return new(resultFinal, graph.Report(treeActions, rolloutActions, rolloutCalls));
    }
}
