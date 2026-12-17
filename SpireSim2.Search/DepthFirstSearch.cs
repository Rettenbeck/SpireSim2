using System.Diagnostics;
using SpireSim2.Core;

namespace SpireSim2.Search;

// Perfect-information reference only. The caller must not use this as a fair live-game policy.
public sealed record SearchLimits(int MaxDepth = 32, long MaxActions = 100_000, TimeSpan? TimeLimit = null);
public sealed record SearchRequest(CombatState Root, SearchLimits Limits, ITerminalEvaluator Evaluator);
public interface ITerminalEvaluator { double Evaluate(CombatState terminal, int rootMaxHp); }
public sealed class HpEvaluator : ITerminalEvaluator
{
    public double Evaluate(CombatState terminal, int rootMaxHp) => terminal.Outcome switch
    {
        CombatOutcome.Defeat => -1,
        CombatOutcome.Victory => Math.Clamp((double)terminal.Creature(terminal.PlayerId).Hp / rootMaxHp, 0, 1),
        _ => throw new ArgumentException("Terminal state required")
    };
}
public enum SearchStatus { Optimal, BestFound, NoTerminalFound }
public sealed record SearchResult(SearchStatus Status, double? Fitness, CombatAction[] Path,
    long Nodes, long Actions, long TerminalNodes, long DepthCutoffs, bool BudgetStopped, TimeSpan Elapsed);
public interface ISearchAlgorithm { SearchResult Search(SearchRequest request, CancellationToken cancellationToken = default); }

public sealed class DepthFirstSearch(CombatSimulator simulator) : ISearchAlgorithm
{
    public SearchResult Search(SearchRequest request, CancellationToken cancellationToken = default)
        => SearchCore(request, cancellationToken, null);

    public DfsExactStateReport SearchWithExactStateDiagnostics(SearchRequest request,
        int maxTrackedNodes = 100_000, CancellationToken cancellationToken = default)
    {
        var diagnostics = new ExactStateDiagnosticsCollector(maxTrackedNodes);
        var result = SearchCore(request, cancellationToken, diagnostics);
        return new(result, diagnostics.Report());
    }

    private SearchResult SearchCore(SearchRequest request, CancellationToken cancellationToken,
        ExactStateDiagnosticsCollector? diagnostics)
    {
        var limits = request.Limits;
        if (limits.MaxDepth < 0 || limits.MaxDepth > 512 || limits.MaxActions < 0 || limits.TimeLimit < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(request));
        var root = request.Root;
        if (!root.IsAlive(root.PlayerId) || root.Creature(root.PlayerId).MaxHp <= 0)
            throw new ArgumentException("Valid player required");
        int maxHp = root.Creature(root.PlayerId).MaxHp;
        var clock = Stopwatch.StartNew();
        var states = new CombatState?[limits.MaxDepth + 1];
        var buffers = new CombatAction[limits.MaxDepth + 1][];
        var path = new CombatAction[limits.MaxDepth];
        CombatAction[] bestPath = [];
        double? best = null;
        long nodes = 0, actions = 0, terminals = 0, cutoffs = 0;
        bool stopped = false;
        bool Stop() => cancellationToken.IsCancellationRequested ||
            (limits.TimeLimit is TimeSpan time && clock.Elapsed >= time);
        void Visit(CombatState state, int depth)
        {
            nodes++;
            diagnostics?.Observe(state, depth);
            if (state.Outcome != CombatOutcome.Ongoing)
            {
                terminals++;
                double value = request.Evaluator.Evaluate(state, maxHp);
                if (!double.IsFinite(value)) throw new InvalidOperationException("Nonfinite fitness");
                if (best is null || value > best.Value)
                {
                    best = value;
                    bestPath = path.AsSpan(0, depth).ToArray();
                }
                return;
            }
            if (Stop()) { stopped = true; return; }
            if (depth == limits.MaxDepth) { cutoffs++; return; }
            var buffer = buffers[depth] ??= new CombatAction[32];
            int count = simulator.GetLegalActions(state, buffer);
            if (count == 0) throw new InvalidOperationException("Ongoing state has no legal decisions");
            if (count > buffer.Length)
            {
                buffers[depth] = buffer = new CombatAction[count];
                simulator.GetLegalActions(state, buffer);
            }
            for (int i = 0; i < count; i++)
            {
                if (Stop() || actions >= limits.MaxActions) { stopped = true; return; }
                var child = states[depth + 1] ??= new CombatState();
                child.CopyFrom(state);
                path[depth] = buffer[i];
                simulator.ApplyAction(child, buffer[i]);
                actions++;
                Visit(child, depth + 1);
                if (stopped) return;
            }
        }
        Visit(root, 0);
        var status = best is null ? SearchStatus.NoTerminalFound :
            stopped || cutoffs != 0 ? SearchStatus.BestFound : SearchStatus.Optimal;
        return new(status, best, bestPath, nodes, actions, terminals, cutoffs, stopped, clock.Elapsed);
    }
}
