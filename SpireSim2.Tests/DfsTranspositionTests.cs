using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class DfsTranspositionTests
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

    private static CombatState Winnable(CombatSimulator sim)
    {
        // Any EndTurn before all three enemies die is fatal. At depth 2,
        // two different target assignments of the same ordered two Strikes
        // yield the same ongoing world (one surviving enemy).
        var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, 1);
        for (int i = 0; i < 3; i++) s.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(s);
        for (int i = 0; i < 3; i++) s.CreateCard((int)CardId.Strike, PileType.Hand);
        return s;
    }

    [Fact]
    public void ProvenOptimalVictoryPreservesFirstWitnessAndReducesWork()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = Winnable(sim);
        var before = root.Clone();
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(root, new(4), new HpEvaluator());
        var plain = dfs.Search(req);
        var table = dfs.SearchWithTranspositions(req);
        Assert.Equal(SearchStatus.Optimal, plain.Status);
        Assert.Equal(1d, plain.Fitness!.Value);
        Assert.Equal(3, plain.Path.Length);
        EqualBoundedResult(plain, table.Result);
        Assert.True(table.Table.Hits > 0);
        Assert.True(table.Result.Actions < plain.Actions);
        Replay(sim, req, table.Result);
        Accounting(table, 100_000);
        CombatStateAudit.Equal(before, root);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(4)] [InlineData(8)]
    public void CompletedDepthBoundPreservesStatusFitnessAndFirstPath(int depth)
    {
        var (sim, root) = TargetSwap();
        var before = root.Clone();
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(root, new(depth, 100_000), new HpEvaluator());
        var plain = dfs.Search(req);
        var table = dfs.SearchWithTranspositions(req);
        EqualBoundedResult(plain, table.Result);
        Assert.Equal(0L, table.Table.AbandonedEntries);
        if (depth == 0) { Assert.Equal(0L, table.Table.Lookups); Assert.Equal(SearchStatus.NoTerminalFound, table.Result.Status); }
        if (depth >= 4) Assert.True(table.Table.Hits > 0);
        if (depth == 8)
        {
            Assert.True(table.Result.Actions < plain.Actions);
            Assert.True(table.Result.DepthCutoffs > 0);
            Assert.Equal(SearchStatus.BestFound, table.Result.Status);
        }
        Replay(sim, req, table.Result);
        Accounting(table, 100_000);
        CombatStateAudit.Equal(before, root);
    }

    [Fact]
    public void FullySearchedBoundWithNoTerminalRemainsUnknown()
    {
        var (sim, root) = TargetSwap();
        root.Creature(root.PlayerId).Hp = 80;
        root.Creature(root.PlayerId).MaxHp = 80;
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(root, new(3), new HpEvaluator());
        var plain = dfs.Search(req);
        var cached = dfs.SearchWithTranspositions(req);
        EqualBoundedResult(plain, cached.Result);
        Assert.Equal(SearchStatus.NoTerminalFound, cached.Result.Status);
        Assert.Null(cached.Result.Fitness);
        Assert.True(cached.Result.DepthCutoffs > 0);
        Assert.True(cached.Table.Hits > 0);
        Accounting(cached, 100_000);
    }

    [Fact]
    public void SameActionBudgetCanCompleteTheBoundWithoutFalseOptimality()
    {
        var (sim, root) = TargetSwap();
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(root, new(8, 100_000), new HpEvaluator());
        var full = dfs.SearchWithTranspositions(req);
        var limited = req with { Limits = new(8, full.Result.Actions) };
        var plain = dfs.Search(limited);
        var table = dfs.SearchWithTranspositions(limited);
        Assert.True(plain.BudgetStopped);
        EqualBoundedResult(full.Result, table.Result);
        Assert.Equal(SearchStatus.BestFound, table.Result.Status); // depth cutoffs remain
        Assert.Equal(limited.Limits.MaxActions, table.Result.Actions);
        Replay(sim, limited, table.Result);
        Accounting(table, 100_000);
    }

    [Theory]
    [InlineData(1)] [InlineData(4)] [InlineData(20)]
    public void CapacityLimitNeverPrunesAnUnstoredState(int capacity)
    {
        var (sim, root) = TargetSwap();
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(root, new(6), new HpEvaluator());
        var plain = dfs.Search(req);
        var cached = dfs.SearchWithTranspositions(req, capacity);
        EqualBoundedResult(plain, cached.Result);
        Assert.True(cached.Table.CapacityMisses > 0);
        Assert.Equal(capacity, cached.Table.PeakEntries);
        if (capacity == 1) { Assert.Equal(0L, cached.Table.Hits); Assert.Equal(plain.Actions, cached.Result.Actions); }
        Accounting(cached, capacity);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(5)] [InlineData(50)] [InlineData(100)]
    public void HardActionBudgetAbandonsIncompleteAncestorsAndReturnsOnlyWitnesses(long budget)
    {
        var (sim, root) = TargetSwap();
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(root, new(8, budget), new HpEvaluator());
        var plain = dfs.Search(req);
        var cached = dfs.SearchWithTranspositions(req);
        Assert.True(cached.Result.BudgetStopped);
        Assert.Equal(budget, cached.Result.Actions);
        Assert.NotEqual(SearchStatus.Optimal, cached.Result.Status);
        Assert.True(cached.Table.AbandonedEntries > 0); // root reservation not completed
        if (plain.Fitness.HasValue)
        {
            Assert.True(cached.Result.Fitness.HasValue);
            Assert.True(cached.Result.Fitness!.Value >= plain.Fitness.Value);
        }
        Replay(sim, req, cached.Result);
        Accounting(cached, 100_000);

        // A subsequent call starts empty; the interrupted table is not reused.
        var full = req with { Limits = new(8, 100_000) };
        EqualBoundedResult(dfs.Search(full), dfs.SearchWithTranspositions(full).Result);
    }

    [Fact]
    public void CancelledAndZeroTimeSearchNeverStoresRootAsCompleted()
    {
        var (sim, root) = TargetSwap();
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(root, new(4), new HpEvaluator());
        var cancelled = new CancellationToken(true);
        var a = dfs.SearchWithTranspositions(req, cancellationToken: cancelled);
        var b = dfs.SearchWithTranspositions(req with { Limits = new(4, TimeLimit: TimeSpan.Zero) });
        foreach (var r in new[] { a, b })
        {
            Assert.True(r.Result.BudgetStopped);
            Assert.Equal(SearchStatus.NoTerminalFound, r.Result.Status);
            Assert.Null(r.Result.Fitness);
            Assert.Equal(0L, r.Result.Actions);
            Assert.Equal(0L, r.Table.Lookups);
            Accounting(r, 100_000);
        }
    }

    [Fact]
    public void TerminalRootEvaluatedEvenAtZeroBudgetAndNeverCached()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1);
        int enemy = root.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(root);
        int card = root.CreateCard((int)CardId.Strike, PileType.Hand);
        sim.ApplyAction(root, new(ActionType.PlayCard, card, enemy));
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(root, new(0, 0), new HpEvaluator());
        var r = dfs.SearchWithTranspositions(req);
        Assert.Equal(SearchStatus.Optimal, r.Result.Status);
        Assert.Equal(1d, r.Result.Fitness!.Value);
        Assert.Empty(r.Result.Path);
        Assert.Equal(0L, r.Table.Lookups);
        Assert.Equal(1L, r.Result.TerminalNodes);
        Accounting(r, 100_000);
    }

    [Fact]
    public void IncompleteReservationsAreInvisibleAndDepthIsPartOfIdentity()
    {
        var (_, root) = TargetSwap();
        var table = new DfsTranspositionTable(4);
        Assert.False(table.TrySkipOrReserve(root, 3, out var first));
        Assert.True(first.HasValue);
        // Same state at another bounded horizon cannot reuse this entry.
        Assert.False(table.TrySkipOrReserve(root, 2, out var shorter));
        Assert.True(shorter.HasValue);
        table.Finish(shorter.Value, false);
        table.Finish(first.Value, true);
        Assert.True(table.TrySkipOrReserve(root.Clone(), 3, out var hit));
        Assert.Null(hit);
        Assert.False(table.TrySkipOrReserve(root, 2, out var retry));
        Assert.True(retry.HasValue);
        table.Finish(retry.Value, true);
        Assert.True(table.TrySkipOrReserve(root, 2, out hit));
        Assert.Null(hit);
        var r = table.Report();
        Assert.Equal(2, r.CompletedEntries);
        Assert.Equal(1L, r.AbandonedEntries);
        Assert.Equal(2L, r.Hits);
        Assert.Equal(2, r.PeakEntries);
    }

    [Fact]
    public void OwnedCompletedKeySurvivesScratchMutationAndFullCapacityStillHits()
    {
        var (_, root) = TargetSwap();
        var table = new DfsTranspositionTable(1);
        Assert.False(table.TrySkipOrReserve(root, 2, out var first));
        Assert.True(first.HasValue);
        for (int i = 0; i < 80; i++) root.CreateCard((int)CardId.Strike, PileType.Draw);
        Assert.False(table.TrySkipOrReserve(root, 2, out var skipped));
        Assert.Null(skipped); // active reservation consumes capacity
        table.Finish(first.Value, true);
        var (_, original) = TargetSwap();
        Assert.True(table.TrySkipOrReserve(original, 2, out var hit));
        Assert.Null(hit);
        var copy = original.Clone();
        copy.EffectRng.NextUInt();
        Assert.False(table.TrySkipOrReserve(copy, 2, out skipped));
        Assert.Null(skipped); // full, exact RNG mismatch is not a cache hit
        var stats = table.Report();
        Assert.Equal(1, stats.CompletedEntries);
        Assert.Equal(1L, stats.Hits);
        Assert.Equal(2L, stats.CapacityMisses);
        Assert.Equal(1, stats.PeakEntries);
        Assert.Equal(stats.StoredKeyIntegers, stats.PeakKeyIntegers);
    }

    [Fact]
    public void SameDepthKeyCollisionsAreCheckedByPayload()
    {
        var a = new DfsTranspositionTable.Ticket(new ExactStateKey(new[] { 1, 2 }, 2, 42), 4);
        var b = new DfsTranspositionTable.Ticket(new ExactStateKey(new[] { 1, 3 }, 2, 42), 4);
        var c = new DfsTranspositionTable.Ticket(new ExactStateKey(new[] { 1, 2 }, 2, 42), 3);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b); Assert.NotEqual(a, c);
        Assert.Equal(3, new HashSet<DfsTranspositionTable.Ticket> { a, b, c }.Count);
    }

    [Fact]
    public void PendingRootAndPureCustomEvaluatorAgreeWithReference()
    {
        var (sim, root) = TargetSwap();
        for (int i = 0; i < 5; i++) root.CreateCard((int)CardId.Strike, PileType.Draw);
        int pact = root.CreateCard((int)CardId.BurningPact, PileType.Hand);
        sim.ApplyAction(root, new(ActionType.PlayCard, pact));
        Assert.Equal(DecisionType.SelectCard, root.PendingDecision.Type);
        var before = root.Clone();
        var dfs = new DepthFirstSearch(sim);
        var req = new SearchRequest(root, new(4), new HpEvaluator());
        // Two different pure evaluators on the same DFS instance; neither
        // completed table nor global incumbent survives the call.
        foreach (var evaluator in new ITerminalEvaluator[] { new HpEvaluator(), new CustomEvaluator() })
        {
            var r = req with { Evaluator = evaluator };
            var cached = dfs.SearchWithTranspositions(r);
            EqualBoundedResult(dfs.Search(r), cached.Result);
            Replay(sim, r, cached.Result);
            Accounting(cached, 100_000);
        }
        CombatStateAudit.Equal(before, root);
    }

    [Fact]
    public void DifferentEvaluatorCannotReusePriorIncumbentAndInvalidCapRejected()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = Winnable(sim);
        var dfs = new DepthFirstSearch(sim);
        var a = new SearchRequest(root, new(4), new HpEvaluator());
        var b = a with { Evaluator = new CustomEvaluator() };
        Assert.Equal(1d, dfs.SearchWithTranspositions(a).Result.Fitness!.Value);
        var changed = dfs.SearchWithTranspositions(b);
        Assert.Equal(0.25, changed.Result.Fitness!.Value);
        EqualBoundedResult(dfs.Search(b), changed.Result);
        Assert.Throws<ArgumentOutOfRangeException>(() => dfs.SearchWithTranspositions(a, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => dfs.SearchWithTranspositions(a, -1));
    }

    private sealed class CustomEvaluator : ITerminalEvaluator
    {
        public double Evaluate(CombatState terminal, int rootMaxHp) =>
            terminal.Outcome == CombatOutcome.Victory ? 0.25 : -0.75;
    }

    private static void EqualBoundedResult(SearchResult plain, SearchResult cached)
    {
        Assert.False(plain.BudgetStopped);
        Assert.False(cached.BudgetStopped);
        Assert.Equal(plain.Status, cached.Status);
        Assert.Equal(plain.Fitness, cached.Fitness);
        Assert.Equal(plain.Path, cached.Path);
        Assert.Equal(plain.DepthCutoffs > 0, cached.DepthCutoffs > 0);
        Assert.True(cached.Actions <= plain.Actions);
    }

    private static void Replay(CombatSimulator sim, SearchRequest req, SearchResult r)
    {
        if (!r.Fitness.HasValue) { Assert.Empty(r.Path); return; }
        Assert.InRange(r.Path.Length, 0, req.Limits.MaxDepth);
        var replay = req.Root.Clone();
        foreach (var action in r.Path)
        {
            Assert.True(sim.IsLegal(replay, action));
            sim.ApplyAction(replay, action);
        }
        Assert.NotEqual(CombatOutcome.Ongoing, replay.Outcome);
        Assert.Equal(r.Fitness.Value, req.Evaluator.Evaluate(replay, req.Root.Creature(req.Root.PlayerId).MaxHp));
    }

    private static void Accounting(DfsTranspositionReport r, int cap)
    {
        var t = r.Table;
        Assert.Equal(r.Result.Actions + 1, r.Result.Nodes);
        Assert.Equal(t.Lookups, t.Hits + t.Reservations + t.CapacityMisses);
        Assert.Equal(t.Reservations, t.CompletedEntries + t.AbandonedEntries);
        Assert.InRange(t.PeakEntries, t.CompletedEntries, cap);
        Assert.True(t.PeakKeyIntegers >= t.StoredKeyIntegers);
        Assert.True(t.Hits <= t.Lookups);
        // All probed visits are ongoing pre-cutoff; no terminal key generation.
        Assert.True(t.Lookups <= r.Result.Nodes - r.Result.TerminalNodes - r.Result.DepthCutoffs);
    }
}
