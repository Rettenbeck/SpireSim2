using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class ExactStateDiagnosticsTests
{
    private static (CombatSimulator sim, CombatState s) Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, 12);
        s.CreateCreature(EntityType.Enemy, 0, 24);
        s.CreateCreature(EntityType.Enemy, 0, 24);
        sim.StartCombat(s);
        s.CreateCard((int)CardId.Strike, PileType.Hand);
        s.CreateCard((int)CardId.Strike, PileType.Hand);
        s.CreateCard((int)CardId.Defend, PileType.Hand);
        return (sim, s);
    }

    private static void Accounting(ExactStateDiagnostics d)
    {
        Assert.Equal(d.ObservedNodes, d.Depths.Sum(x => x.Nodes));
        Assert.Equal(d.UniqueStates, d.Depths.Sum(x => x.UniqueFirstSeen));
        Assert.Equal(d.SameDepthDuplicates, d.Depths.Sum(x => x.SameDepthDuplicates));
        Assert.Equal(d.CrossDepthNewPairs, d.Depths.Sum(x => x.CrossDepthNewPairs));
        Assert.Equal(d.OngoingSameDepthDuplicates, d.Depths.Sum(x => x.OngoingSameDepthDuplicates));
        Assert.Equal(d.TerminalDuplicates, d.Depths.Sum(x => x.TerminalDuplicates));
        Assert.Equal(d.DuplicateStates, d.SameDepthDuplicates + d.CrossDepthNewPairs);
        Assert.Equal(d.UniqueStateDepthPairs, d.UniqueStates + d.CrossDepthNewPairs);
        Assert.All(d.Depths, x => Assert.Equal(x.Nodes, x.UniqueFirstSeen + x.SameDepthDuplicates + x.CrossDepthNewPairs));
        Assert.True(d.StoredKeyIntegers > 0);
    }

    [Fact]
    public void SameAndCrossDepthRepeatsHaveDifferentAccounting()
    {
        var (_, s) = Setup();
        var c = new ExactStateDiagnosticsCollector(20);
        c.Observe(s, 3); c.Observe(s, 2); c.Observe(s, 3); c.Observe(s, 2);
        var b = s.Clone(); b.Player.Energy--;
        c.Observe(b, 2);
        var d = c.Report();
        Accounting(d);
        Assert.Equal(5, d.ObservedNodes);
        Assert.Equal(2, d.UniqueStates);
        Assert.Equal(2, d.SameDepthDuplicates);
        Assert.Equal(1, d.CrossDepthNewPairs);
        Assert.Equal(2, d.OngoingSameDepthDuplicates);
        Assert.Equal(0, d.TerminalDuplicates);
    }

    [Fact]
    public void ReplayedMctsNodesAreNotTranspositions()
    {
        var (_, s) = Setup();
        var c = new ExactStateDiagnosticsCollector(20);
        c.ObserveTreeNode(0, s, 0);
        for (int i = 0; i < 100; i++) c.ObserveTreeNode(0, s, 0);
        c.ObserveTreeNode(1, s, 1); c.ObserveTreeNode(2, s, 1);
        var d = c.Report();
        Accounting(d);
        Assert.Equal(3, d.ObservedNodes);
        Assert.Equal(1, d.UniqueStates);
        Assert.Equal(1, d.CrossDepthNewPairs);
        Assert.Equal(1, d.SameDepthDuplicates);
    }

    [Fact]
    public void DfsFindsRealTranspositionsButDoesNotPrune()
    {
        var (sim, s) = Setup();
        var before = s.Clone();
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(s, new(3), new HpEvaluator());
        var a = dfs.Search(req); var b = dfs.SearchWithExactStateDiagnostics(req);
        EqualDfs(a, b.Result);
        Accounting(b.Diagnostics);
        Assert.Equal(a.Nodes, (long)b.Diagnostics.ObservedNodes);
        Assert.True(b.Diagnostics.OngoingSameDepthDuplicates > 0);
        Assert.Contains(b.Diagnostics.Depths, d => d.Depth == 2 && d.OngoingSameDepthDuplicates > 0);
        Assert.False(b.Diagnostics.Truncated);
        CombatStateAudit.Equal(before, s);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MctsReportsOnlyReachedNodesAndPreservesResults(bool randomTies)
    {
        var (sim, s) = Setup();
        var before = s.Clone();
        var mcts = new MonteCarloTreeSearch(sim);
        var req = new MctsRequest(s, new(600), new HpEvaluator(), CaptureBest: true, RandomTies: randomTies);
        var a = mcts.Search(req); var b = mcts.SearchWithExactStateDiagnostics(req);
        EqualMcts(a, b.Result);
        Accounting(b.Diagnostics);
        Assert.InRange(b.Diagnostics.ObservedNodes, 1, a.Nodes);
        Assert.True(b.Diagnostics.ObservedNodes <= a.Actions + 1);
        Assert.False(b.Diagnostics.Truncated);
        CombatStateAudit.Equal(before, s);
    }

    [Fact]
    public void CapsLimitDiagnosticStorageNotSearchWork()
    {
        var (sim, s) = Setup();
        var dfs = new DepthFirstSearch(sim);
        var mcts = new MonteCarloTreeSearch(sim);
        var dreq = new SearchRequest(s, new(3), new HpEvaluator());
        var mreq = new MctsRequest(s, new(100), new HpEvaluator(), CaptureBest: true);
        var d = dfs.SearchWithExactStateDiagnostics(dreq, 1);
        var m = mcts.SearchWithExactStateDiagnostics(mreq, 1);
        Assert.True(d.Diagnostics.Truncated); Assert.True(m.Diagnostics.Truncated);
        Assert.Equal(1, d.Diagnostics.ObservedNodes); Assert.Equal(1, m.Diagnostics.ObservedNodes);
        Accounting(d.Diagnostics); Accounting(m.Diagnostics);
        EqualDfs(dfs.Search(dreq), d.Result);
        EqualMcts(mcts.Search(mreq), m.Result);
        Assert.Throws<ArgumentOutOfRangeException>(() => dfs.SearchWithExactStateDiagnostics(dreq, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => mcts.SearchWithExactStateDiagnostics(mreq, -1));
    }

    [Fact]
    public void ZeroBudgetsCancellationAndTerminalRootsPreserveSemantics()
    {
        var (sim, s) = Setup();
        var dfs = new DepthFirstSearch(sim);
        var mcts = new MonteCarloTreeSearch(sim);
        foreach (var limits in new[] { new SearchLimits(0), new SearchLimits(3, 0), new SearchLimits(3, 1) })
        {
            var req = new SearchRequest(s, limits, new HpEvaluator());
            EqualDfs(dfs.Search(req), dfs.SearchWithExactStateDiagnostics(req).Result);
        }
        foreach (var limits in new[] { new MctsLimits(0), new MctsLimits(3, MaxActions: 0), new MctsLimits(3, MaxTrajectoryActions: 1) })
        {
            var req = new MctsRequest(s, limits, new HpEvaluator());
            EqualMcts(mcts.Search(req), mcts.SearchWithExactStateDiagnostics(req).Result);
        }
        var ct = new CancellationToken(true);
        var dr = new SearchRequest(s, new(3), new HpEvaluator());
        var mr = new MctsRequest(s, new(3), new HpEvaluator());
        EqualDfs(dfs.Search(dr, ct), dfs.SearchWithExactStateDiagnostics(dr, cancellationToken: ct).Result);
        EqualMcts(mcts.Search(mr, ct), mcts.SearchWithExactStateDiagnostics(mr, cancellationToken: ct).Result);
        // Build a terminal state through normal simulation.
        var terminal = new CombatState(42);
        terminal.CreateCreature(EntityType.Player, 0, 1);
        terminal.CreateCreature(EntityType.Enemy, 0, 40);
        sim.StartCombat(terminal);
        sim.ApplyAction(terminal, new(ActionType.EndTurn));
        Assert.Equal(CombatOutcome.Defeat, terminal.Outcome);
        var td = dfs.SearchWithExactStateDiagnostics(dr with { Root = terminal });
        var tm = mcts.SearchWithExactStateDiagnostics(mr with { Root = terminal });
        Assert.Equal(1, td.Diagnostics.ObservedNodes);
        Assert.Equal(1, tm.Diagnostics.ObservedNodes);
        Assert.Equal(1, Assert.Single(td.Diagnostics.Depths).TerminalNodes);
        Assert.Equal(1, Assert.Single(tm.Diagnostics.Depths).TerminalNodes);
        Assert.Equal(SearchStatus.Optimal, td.Result.Status);
        Assert.Equal(MctsStopReason.TerminalRoot, tm.Result.StopReason);
    }

    private static void EqualDfs(SearchResult a, SearchResult b)
    {
        Assert.Equal(a.Status, b.Status); Assert.Equal(a.Fitness, b.Fitness);
        Assert.Equal(a.Path, b.Path); Assert.Equal(a.Nodes, b.Nodes);
        Assert.Equal(a.Actions, b.Actions); Assert.Equal(a.TerminalNodes, b.TerminalNodes);
        Assert.Equal(a.DepthCutoffs, b.DepthCutoffs); Assert.Equal(a.BudgetStopped, b.BudgetStopped);
    }

    private static void EqualMcts(MctsResult a, MctsResult b)
    {
        Assert.Equal(a.Recommendation, b.Recommendation); Assert.Equal(a.MeanFitness, b.MeanFitness);
        Assert.Equal(a.RootActions, b.RootActions); Assert.Equal(a.BestPath, b.BestPath);
        Assert.Equal(a.BestFitness, b.BestFitness);
        Assert.Equal(a.CompletedIterations, b.CompletedIterations); Assert.Equal(a.IncompleteIterations, b.IncompleteIterations);
        Assert.Equal(a.Nodes, b.Nodes); Assert.Equal(a.Actions, b.Actions);
        Assert.Equal(a.Wins, b.Wins); Assert.Equal(a.Losses, b.Losses); Assert.Equal(a.StopReason, b.StopReason);
    }
}
