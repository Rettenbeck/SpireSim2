using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class MctsTranspositionTests
{
    private static (CombatSimulator sim, CombatState root) TargetSwap()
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

    [Fact]
    public void RealDiamondSharesOutgoingEdgeButNotOtherIncomingVisits()
    {
        var (sim, root) = TargetSwap();
        int aCard = root.Pile(PileType.Hand)[0], bCard = root.Pile(PileType.Hand)[1];
        int e1 = root.EnemyIds[0], e2 = root.EnemyIds[1];
        var firstA = new CombatAction(ActionType.PlayCard, aCard, e1);
        var firstB = new CombatAction(ActionType.PlayCard, aCard, e2);
        var secondA = new CombatAction(ActionType.PlayCard, bCard, e2);
        var secondB = new CombatAction(ActionType.PlayCard, bCard, e1);
        var graph = new MctsTranspositionGraph(20);
        graph.Expand(0, new[] { firstA, firstB });
        var a = root.Clone(); var b = root.Clone();
        sim.ApplyAction(a, firstA); sim.ApplyAction(b, firstB);
        int na = graph.Follow(0, 0, a), nb = graph.Follow(0, 1, b);
        Assert.NotEqual(na, nb);
        graph.Expand(na, new[] { secondA }); graph.Expand(nb, new[] { secondB });
        int ea = graph.GetNode(na).FirstEdge, eb = graph.GetNode(nb).FirstEdge;
        sim.ApplyAction(a, secondA); sim.ApplyAction(b, secondB);
        CombatStateAudit.Equal(a, b);
        int x = graph.Follow(na, ea, a);
        Assert.Equal(x, graph.Follow(nb, eb, b));
        Assert.Equal(2, graph.GetNode(x).Incoming);
        Assert.Equal(2, graph.GetNode(x).Depth);
        var end = new CombatAction(ActionType.EndTurn);
        graph.Expand(x, new[] { end });
        int ex = graph.GetNode(x).FirstEdge;
        sim.ApplyAction(a, end); sim.ApplyAction(b, end);
        int next = graph.Follow(x, ex, a);
        Assert.Equal(next, graph.Follow(x, ex, b)); // no extra lookup
        graph.Backup(new() { 0, ea, ex }, 1);
        Assert.Equal(0, graph.GetEdge(1).Visits);
        Assert.Equal(0, graph.GetEdge(eb).Visits);
        Assert.Equal(1, graph.GetNode(x).Visits);
        graph.Backup(new() { 1, eb, ex }, -0.5);
        Assert.Equal(1, graph.GetEdge(ea).Visits);
        Assert.Equal(1d, graph.GetEdge(ea).Sum);
        Assert.Equal(1, graph.GetEdge(eb).Visits);
        Assert.Equal(-0.5, graph.GetEdge(eb).Sum);
        Assert.Equal(2, graph.GetEdge(ex).Visits);
        Assert.Equal(0.5, graph.GetEdge(ex).Sum);
        Assert.Equal(2, graph.GetNode(x).Visits);
        Assert.Equal(2, graph.GetNode(0).Visits);
        var stats = graph.Report(6, 0, 0);
        Assert.Equal(5, stats.StateNodes);
        Assert.Equal(5, stats.LinkedEdges);
        Assert.Equal(5, stats.KeyLookups);
        Assert.Equal(1, stats.KeyHits);
        Assert.Equal(1, stats.SharedNodes);
        Assert.Equal(8L, stats.NodeVisits);
        Assert.Equal(6L, stats.EdgeVisits);
    }

    [Fact]
    public void LayersPreventExactWorldCycleAndCompareCollisionPayloads()
    {
        var (_, root) = TargetSwap();
        var graph = new MctsTranspositionGraph(10);
        var end = new CombatAction(ActionType.EndTurn);
        // Synthetic repeated world tests the graph layer rule independent of
        // whether a specific real combat has an exact cycle.
        graph.Expand(0, new[] { end });
        int one = graph.Follow(0, 0, root);
        graph.Expand(one, new[] { end });
        int two = graph.Follow(one, graph.GetNode(one).FirstEdge, root);
        Assert.NotEqual(one, two);
        Assert.Equal(1, graph.GetNode(one).Depth);
        Assert.Equal(2, graph.GetNode(two).Depth);
        Assert.Equal(0, graph.Report(2, 0, 0).KeyHits);
        var a = new MctsTranspositionGraph.LayerKey(new ExactStateKey(new[] { 1, 2 }, 2, 42), 1);
        var b = new MctsTranspositionGraph.LayerKey(new ExactStateKey(new[] { 1, 3 }, 2, 42), 1);
        var c = new MctsTranspositionGraph.LayerKey(a.Key, 2);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b); Assert.NotEqual(a, c);
    }

    [Fact]
    public void CapacityPreservesHitsAndRngDifferencesDoNotMerge()
    {
        var (_, root) = TargetSwap();
        var graph = new MctsTranspositionGraph(1);
        graph.Expand(0, new[] { new CombatAction(ActionType.EndTurn),
            new CombatAction(ActionType.PlayCard, 3, 1), new CombatAction(ActionType.PlayCard, 3, 2) });
        int first = graph.Follow(0, 0, root);
        // Force scratch growth with a distinct state while full.
        var large = root.Clone();
        for (int i = 0; i < 80; i++) large.CreateCard((int)CardId.Strike, PileType.Draw);
        Assert.NotEqual(first, graph.Follow(0, 1, large));
        Assert.Equal(first, graph.Follow(0, 2, root.Clone()));
        var stats = graph.Report(3, 0, 0);
        Assert.Equal(1, stats.KeyHits);
        Assert.Equal(1, stats.TableEntries);
        Assert.Equal(1, stats.UnindexedNodes);
        var rngGraph = new MctsTranspositionGraph(10);
        rngGraph.Expand(0, new[] { new CombatAction(ActionType.EndTurn), new CombatAction(ActionType.PlayCard, 3, 1) });
        var changed = root.Clone();
        changed.EffectRng.NextUInt();
        Assert.NotEqual(rngGraph.Follow(0, 0, root), rngGraph.Follow(0, 1, changed));
        Assert.Equal(0, rngGraph.Report(2, 0, 0).KeyHits);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DisabledSharingMatchesTreeExactlyApartFromNodeCounting(bool ties, bool pending)
    {
        var (sim, root) = TargetSwap();
        if (pending)
        {
            for (int i = 0; i < 5; i++) root.CreateCard((int)CardId.Strike, PileType.Draw);
            int pact = root.CreateCard((int)CardId.BurningPact, PileType.Hand);
            sim.ApplyAction(root, new(ActionType.PlayCard, pact));
            Assert.Equal(DecisionType.SelectCard, root.PendingDecision.Type);
        }
        var before = root.Clone();
        var search = new MonteCarloTreeSearch(sim);
        var req = new MctsRequest(root, new(600), new HpEvaluator(), 123, CaptureBest: true, RandomTies: ties);
        var plain = search.Search(req);
        var graph = search.SearchWithTranspositions(req, 0);
        EqualResult(plain, graph.Result, false);
        Assert.Equal(0, graph.Graph.KeyLookups);
        Assert.Equal(0, graph.Graph.KeyHits);
        Assert.Equal(graph.Graph.StateNodes - 1, graph.Graph.UnindexedNodes);
        Assert.Equal(plain.Nodes, graph.Graph.AllocatedEdges + 1);
        Accounting(graph, 0);
        Replay(sim, req, graph.Result);
        CombatStateAudit.Equal(before, root);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActualSearchMergesAndIsDeterministicWithReplayableWitness(bool ties)
    {
        var (sim, root) = TargetSwap();
        var before = root.Clone();
        var search = new MonteCarloTreeSearch(sim);
        var req = new MctsRequest(root, new(600), new HpEvaluator(), 123, CaptureBest: true, RandomTies: ties);
        var a = search.SearchWithTranspositions(req);
        var b = search.SearchWithTranspositions(req);
        EqualResult(a.Result, b.Result, true);
        Assert.Equal(a.Graph, b.Graph);
        Assert.True(a.Graph.KeyHits > 0);
        Assert.True(a.Graph.SharedNodes > 0);
        Assert.Equal(600, a.Result.CompletedIterations);
        Accounting(a, 100_000);
        Replay(sim, req, a.Result);
        CombatStateAudit.Equal(before, root);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    public void TableCapIsNotSearchBudget(int cap)
    {
        var (sim, root) = TargetSwap();
        var req = new MctsRequest(root, new(600), new HpEvaluator(), CaptureBest: true);
        var report = new TranspositionMonteCarloTreeSearch(sim).Search(req, cap);
        Assert.Equal(600, report.Result.CompletedIterations);
        Assert.True(report.Graph.UnindexedNodes > 0);
        Assert.InRange(report.Graph.TableEntries, 0, cap);
        Accounting(report, cap);
        Replay(sim, req, report.Result);
    }

    [Fact]
    public void UniqueOptimumAndTerminalRootPreserveContract()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1);
        int enemy = root.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(root);
        int card = root.CreateCard((int)CardId.Strike, PileType.Hand);
        var action = new CombatAction(ActionType.PlayCard, card, enemy);
        var req = new MctsRequest(root, new(600), new HpEvaluator(), CaptureBest: true);
        var search = new TranspositionMonteCarloTreeSearch(sim);
        var r = search.Search(req);
        Assert.Equal(action, r.Result.Recommendation!.Value);
        Assert.Equal(600L, r.Result.Actions);
        Assert.Equal(3, r.Result.Nodes);
        Assert.Equal(0, r.Graph.KeyHits);
        Assert.Equal(1d, r.Result.MeanFitness!.Value);
        Assert.Equal(1d, r.Result.BestFitness!.Value);
        Replay(sim, req, r.Result);
        Accounting(r, 100_000);
        sim.ApplyAction(root, action);
        var terminal = search.Search(req with { Limits = new(0) });
        Assert.Equal(MctsStopReason.TerminalRoot, terminal.Result.StopReason);
        Assert.Null(terminal.Result.Recommendation);
        Assert.Equal(1d, terminal.Result.BestFitness!.Value);
        Assert.Equal(0L, terminal.Graph.NodeVisits);
        Assert.Equal(1, terminal.Graph.StateNodes);
        Replay(sim, req, terminal.Result);
        Accounting(terminal, 100_000);
    }

    [Fact]
    public void IncompleteIterationAddsNoVisitsEvenWhenLinkCreated()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 20);
        root.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(root);
        var search = new TranspositionMonteCarloTreeSearch(sim);
        foreach (var limits in new[] { new MctsLimits(600, MaxTrajectoryActions: 1), new MctsLimits(600, MaxActions: 1) })
        {
            var r = search.Search(new(root, limits, new HpEvaluator(), CaptureBest: true));
            Assert.Equal(0, r.Result.CompletedIterations);
            Assert.Equal(1, r.Result.IncompleteIterations);
            Assert.Equal(1L, r.Result.Actions);
            Assert.Equal(1, r.Graph.LinkedEdges);
            Assert.Equal(0L, r.Graph.EdgeVisits);
            Assert.Equal(0L, r.Graph.NodeVisits);
            Assert.Null(r.Result.Recommendation);
            Assert.Null(r.Result.BestFitness);
            Assert.Equal(0, Assert.Single(r.Result.RootActions).Visits);
            Accounting(r, 100_000);
        }
    }

    [Fact]
    public void ZeroBudgetsCancellationAndInvalidLimitsAreExplicit()
    {
        var (sim, root) = TargetSwap();
        var search = new TranspositionMonteCarloTreeSearch(sim);
        var req = new MctsRequest(root, new(600), new HpEvaluator());
        var variants = new[] {
            (search.Search(req with { Limits = new(0) }), MctsStopReason.IterationLimit),
            (search.Search(req with { Limits = new(600, MaxActions: 0) }), MctsStopReason.ActionBudget),
            (search.Search(req with { Limits = new(600, TimeLimit: TimeSpan.Zero) }), MctsStopReason.TimeLimit),
            (search.Search(req, cancellationToken: new CancellationToken(true)), MctsStopReason.Cancelled)
        };
        foreach (var (r, reason) in variants)
        {
            Assert.Equal(reason, r.Result.StopReason);
            Assert.Null(r.Result.Recommendation);
            Assert.Equal(0L, r.Result.Actions);
            Assert.Equal(1, r.Graph.StateNodes);
            Accounting(r, 100_000);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => search.Search(req, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => search.Search(req with { Limits = new(-1) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => search.Search(req with { Limits = new(600, Exploration: double.NaN) }));
    }

    [Fact]
    public void PendingAndWideRootPreserveLegalActions()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < 40; i++) root.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(root);
        root.CreateCard((int)CardId.Strike, PileType.Hand);
        var search = new TranspositionMonteCarloTreeSearch(sim);
        var req = new MctsRequest(root, new(1, MaxTrajectoryActions: 1), new HpEvaluator());
        var wide = search.Search(req);
        Assert.Equal(41, wide.Result.RootActions.Length);
        int pact = root.CreateCard((int)CardId.BurningPact, PileType.Hand);
        sim.ApplyAction(root, new(ActionType.PlayCard, pact));
        var before = root.Clone();
        var r = search.Search(req);
        Assert.Equal(CombatStateAudit.Actions(sim, root), r.Result.RootActions.Select(a => a.Action).ToArray());
        Accounting(r, 100_000);
        CombatStateAudit.Equal(before, root);
    }

    private static void EqualResult(MctsResult a, MctsResult b, bool compareNodes)
    {
        Assert.Equal(a.Recommendation, b.Recommendation); Assert.Equal(a.MeanFitness, b.MeanFitness);
        Assert.Equal(a.RootActions, b.RootActions); Assert.Equal(a.BestPath, b.BestPath);
        Assert.Equal(a.BestFitness, b.BestFitness); Assert.Equal(a.CompletedIterations, b.CompletedIterations);
        Assert.Equal(a.IncompleteIterations, b.IncompleteIterations); Assert.Equal(a.Actions, b.Actions);
        if (compareNodes) Assert.Equal(a.Nodes, b.Nodes);
        Assert.Equal(a.Wins, b.Wins); Assert.Equal(a.Losses, b.Losses); Assert.Equal(a.StopReason, b.StopReason);
    }

    private static void Accounting(MctsTranspositionReport r, int cap)
    {
        var g = r.Graph; var s = r.Result;
        Assert.Equal(s.Nodes, g.StateNodes);
        Assert.Equal(s.Actions, g.TreeActions + g.RolloutActions);
        Assert.Equal(s.CompletedIterations, s.Wins + s.Losses);
        Assert.Equal(s.CompletedIterations, s.RootActions.Sum(x => x.Visits));
        Assert.Equal(g.LinkedEdges, g.StateNodes - 1 + g.KeyHits);
        Assert.Equal(g.StateNodes - 1, g.TableEntries + g.UnindexedNodes);
        Assert.InRange(g.TableEntries, 0, cap);
        Assert.Equal(g.NodeVisits, g.EdgeVisits + s.CompletedIterations);
        Assert.True(g.EdgeVisits <= g.TreeActions);
        Assert.True(g.LinkedEdges <= g.AllocatedEdges);
        Assert.True(g.SharedNodes <= g.KeyHits);
    }

    private static void Replay(CombatSimulator sim, MctsRequest req, MctsResult r)
    {
        if (!r.BestFitness.HasValue) { Assert.Empty(r.BestPath); return; }
        Assert.InRange(r.BestPath.Length, 0, req.Limits.MaxTrajectoryActions);
        var state = req.Root.Clone();
        foreach (var action in r.BestPath)
        {
            Assert.True(sim.IsLegal(state, action)); sim.ApplyAction(state, action);
        }
        Assert.NotEqual(CombatOutcome.Ongoing, state.Outcome);
        Assert.Equal(r.BestFitness.Value, req.Evaluator.Evaluate(state, req.Root.Creature(req.Root.PlayerId).MaxHp));
    }
}
