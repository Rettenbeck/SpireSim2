using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class InformationDiagnosticsTests
{
    private static (CombatSimulator sim, CombatState s) Setup(int hp = 80, int enemy = 40)
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, hp);
        s.CreateCreature(EntityType.Enemy, 0, enemy);
        sim.StartCombat(s);
        return (sim, s);
    }

    private static void EqualResult(MctsResult a, MctsResult b)
    {
        Assert.Equal(a.Recommendation, b.Recommendation);
        Assert.Equal(a.MeanFitness, b.MeanFitness);
        Assert.Equal(a.RootActions, b.RootActions);
        Assert.Equal(a.CompletedIterations, b.CompletedIterations);
        Assert.Equal(a.IncompleteIterations, b.IncompleteIterations);
        Assert.Equal(a.Actions, b.Actions);
        Assert.Equal(a.Nodes, b.Nodes);
        Assert.Equal(a.Wins, b.Wins);
        Assert.Equal(a.Losses, b.Losses);
        Assert.Equal(a.StopReason, b.StopReason);
    }

    private static void CheckAccounting(InformationSearchDiagnostics d)
    {
        Assert.Equal(d.Result.CompletedIterations + d.Result.IncompleteIterations, d.Samples);
        Assert.Equal(d.Result.Actions, d.TreeActions + d.RolloutActions);
        Assert.Equal(d.TreeActions, d.KeyCalls + d.TerminalTransitions + d.UnsupportedTransitions);
        Assert.Equal(d.KeyCalls, d.KeyHits + d.KeyMisses);
        Assert.Equal((long)d.Result.Nodes - 1, d.KeyMisses);
        Assert.Equal(d.Result.Nodes, d.Depths.Sum(x => x.Nodes));
        Assert.Equal(d.KeyMisses, d.Depths.Sum(x => x.Outcomes));
        Assert.Equal(d.Result.CompletedIterations, d.RootEdges.Sum(e => e.Visits));
        Assert.All(d.Depths, x =>
        {
            Assert.True(x.ZeroVisitNodes + x.OneVisitNodes <= x.Nodes);
            Assert.True(x.VisitedEdges <= x.Edges);
            Assert.True(x.UnorderedHandGroups <= x.IdentityGroups && x.IdentityGroups <= x.ProjectionEligible);
            Assert.True(x.ProjectionEligible <= x.Outcomes);
        });
    }

    [Fact]
    public void InstrumentationDoesNotChangeSearchOrSourceAndDetectsDuplicateOutcomes()
    {
        var (sim, s) = Setup();
        for (int i = 0; i < 6; i++) s.CreateCard((int)CardId.Strike, PileType.Draw);
        var before = s.Clone();
        var search = new InformationSetMonteCarloTreeSearch(sim);
        var request = new InformationSearchRequest(new(sim, s), new(200), new HpEvaluator());
        var plain = search.Search(request);
        var timed = search.SearchWithDiagnostics(request);
        var projected = search.SearchWithDiagnostics(request, inspectCardIdentity: true);
        EqualResult(plain, timed.Result); EqualResult(plain, projected.Result);
        CheckAccounting(timed); CheckAccounting(projected);
        Assert.False(timed.CardProjectionEnabled); Assert.True(projected.CardProjectionEnabled);
        Assert.Equal(0L, timed.Depths.Sum(x => x.ProjectionEligible));
        Assert.True(projected.KeyHits > 0);
        var edge = Assert.Single(projected.RootEdges);
        Assert.Equal(ActionType.EndTurn, edge.Action.Type);
        Assert.True(edge.Outcomes > 1);
        Assert.Equal(edge.Outcomes, edge.ProjectionEligible);
        Assert.Equal(1, edge.IdentityGroups);
        Assert.Equal(1, edge.UnorderedHandGroups);
        CombatStateAudit.Equal(before, s);
    }

    [Fact]
    public void TerminalAndInterruptedWorkAreCountedSeparately()
    {
        var (sim, s) = Setup(1, 6);
        s.CreateCard((int)CardId.Strike, PileType.Hand);
        var search = new InformationSetMonteCarloTreeSearch(sim);
        var req = new InformationSearchRequest(new(sim, s), new(20), new HpEvaluator());
        var d = search.SearchWithDiagnostics(req, true);
        CheckAccounting(d);
        Assert.Equal(20L, d.TerminalTransitions);
        Assert.Equal(0L, d.KeyCalls);
        Assert.Equal(0, d.RolloutCalls);
        Assert.Equal(1, d.Result.Nodes);
        var cancelled = search.SearchWithDiagnostics(req, true, new CancellationToken(true));
        CheckAccounting(cancelled);
        Assert.Equal(MctsStopReason.Cancelled, cancelled.Result.StopReason);
        Assert.Equal(0, cancelled.Samples);
        var zero = search.SearchWithDiagnostics(req with { Limits = new(0) });
        CheckAccounting(zero);
        Assert.Equal(0, zero.Samples);

        var (sim2, s2) = Setup();
        var req2 = new InformationSearchRequest(new(sim2, s2), new(10, MaxTrajectoryActions: 1), new HpEvaluator());
        var cutoff = new InformationSetMonteCarloTreeSearch(sim2).SearchWithDiagnostics(req2, true);
        CheckAccounting(cutoff);
        Assert.Equal(MctsStopReason.TrajectoryLimit, cutoff.Result.StopReason);
        Assert.Equal(1, cutoff.Result.IncompleteIterations);
        Assert.Equal(0, cutoff.Result.CompletedIterations);
        Assert.Equal(1L, cutoff.KeyMisses);
        Assert.Equal(2, cutoff.Depths.Sum(x => x.ZeroVisitNodes));
    }

    [Fact]
    public void ProjectionSeparatesIdentityAndHandOrderFromOtherVisibleDifferences()
    {
        var (_, s) = Setup();
        int a = s.CreateCard((int)CardId.Strike, PileType.Hand);
        int b = s.CreateCard((int)CardId.Strike, PileType.Draw);
        int c = s.CreateCard((int)CardId.Defend, PileType.Hand);
        int discard1 = s.CreateCard((int)CardId.Bash, PileType.Discard);
        s.CreateCard((int)CardId.Defend, PileType.Discard);
        Assert.True(InformationCardProjection.TryCreate(s, out string id, out string hand));
        var other = s.Clone();
        other.MoveCard(a, PileType.None); other.MoveCard(c, PileType.None);
        other.MoveCard(b, PileType.Hand); other.MoveCard(c, PileType.Hand); other.MoveCard(a, PileType.Draw);
        Assert.NotEqual(InformationKey.Create(s), InformationKey.Create(other));
        Assert.True(InformationCardProjection.TryCreate(other, out string id2, out string hand2));
        Assert.Equal(id, id2); Assert.Equal(hand, hand2);
        other.MoveCard(b, PileType.None); other.MoveCard(b, PileType.Hand);
        Assert.True(InformationCardProjection.TryCreate(other, out id2, out hand2));
        Assert.NotEqual(id, id2); Assert.Equal(hand, hand2);
        other.MoveCard(discard1, PileType.None); other.MoveCard(discard1, PileType.Discard);
        Assert.True(InformationCardProjection.TryCreate(other, out _, out hand2));
        Assert.NotEqual(hand, hand2);
        other.CopyFrom(s);
        other.Attributes(a).GetOrAdd(AttributeType.BonusDamage) = 0;
        Assert.True(InformationCardProjection.TryCreate(other, out _, out hand2));
        Assert.NotEqual(hand, hand2);
        other.CopyFrom(s);
        other.SetUpgraded(a, true);
        Assert.True(InformationCardProjection.TryCreate(other, out _, out hand2));
        Assert.NotEqual(hand, hand2);
    }

    [Fact]
    public void ProjectionRefusesCardReferencesAndPendingContinuations()
    {
        var (sim, s) = Setup();
        int strike = s.CreateCard((int)CardId.Strike, PileType.Hand);
        var owned = s.Clone();
        owned.CreateOwned(EntityType.Modifier, 0, strike);
        Assert.False(InformationCardProjection.TryCreate(owned, out _, out _));
        var subscribed = s.Clone();
        int listener = subscribed.CreateCard((int)CardId.HowlFromBeyond, PileType.Hand);
        sim.RegisterEntity(subscribed, listener);
        Assert.False(InformationCardProjection.TryCreate(subscribed, out _, out _));
        int pact = s.CreateCard((int)CardId.BurningPact, PileType.Hand);
        sim.ApplyAction(s, new(ActionType.PlayCard, pact));
        Assert.True(InformationKey.Supports(s));
        Assert.False(InformationCardProjection.TryCreate(s, out _, out _));
    }

    [Fact]
    public void PendingRootAndMeanRecommendationRemainUnchanged()
    {
        var (sim, s) = Setup(1, 6);
        int pact = s.CreateCard((int)CardId.BurningPact, PileType.Hand);
        int defend = s.CreateCard((int)CardId.Defend, PileType.Hand);
        s.CreateCard((int)CardId.Strike, PileType.Draw);
        sim.ApplyAction(s, new(ActionType.PlayCard, pact));
        var before = s.Clone();
        var search = new InformationSetMonteCarloTreeSearch(sim);
        var request = new InformationSearchRequest(new(sim, s), new(200), new HpEvaluator(), RecommendByMean: true);
        var d = search.SearchWithDiagnostics(request, true);
        EqualResult(search.Search(request), d.Result);
        CheckAccounting(d);
        Assert.Equal(new CombatAction(ActionType.SelectCard, defend), d.Result.Recommendation!.Value);
        CombatStateAudit.Equal(before, s);
    }
}
