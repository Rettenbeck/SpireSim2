using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class PimcTests
{
    private static (CombatSimulator sim, CombatState state, CombatAction win) Setup()
    {
        var sim = new CombatSimulator(StarterData.Create()); var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, 1); int enemy = s.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(s); int card = s.CreateCard((int)CardId.Strike, PileType.Hand);
        s.CreateCard((int)CardId.Defend, PileType.Draw); s.CreateCard((int)CardId.Bash, PileType.Draw);
        return (sim, s, new(ActionType.PlayCard, card, enemy));
    }
    [Fact] public void BothAggregationsFindUniqueOptimum()
    {
        var (sim,s,win) = Setup(); var before = s.Clone(); var obs = new CombatObservation(sim,s);
        foreach (var mode in Enum.GetValues<PimcAggregation>())
        {
            var r = new PimcSearch(sim).Search(new(obs, 4, new(100), new HpEvaluator(), Aggregation: mode));
            Assert.Equal(win, r.Recommendation!.Value); Assert.Equal(4,r.CompleteWorlds);
            Assert.Equal(400L,r.CompletedIterations); Assert.Equal(400L,r.RootActions.Sum(a=>a.Visits));
            Assert.All(r.RootActions,a=>Assert.Equal(4,a.SampledWorlds));
            Assert.Equal(1d,r.RootActions.Single(a=>a.Action==win).MeanFitness!.Value);
        }
        CombatStateAudit.Equal(before,s);
    }
    [Fact] public void HiddenStateDoesNotAffectRecommendationOrStatistics()
    {
        var (sim,s,_) = Setup(); var other = s.Clone(); int id = other.Pile(PileType.Draw)[0];
        other.MoveCard(id,PileType.None); other.MoveCard(id,PileType.Draw); other.DeckRng = new Pcg32(99,1);
        var search = new PimcSearch(sim); var req = new PimcRequest(new(sim,s), 3,new(100),new HpEvaluator());
        var a = search.Search(req); var b = search.Search(req with { Observation = new(sim,other) });
        Assert.Equal(a.RootActions,b.RootActions); Assert.Equal(a.Recommendation,b.Recommendation); Assert.Equal(a.Actions,b.Actions);
    }
    [Fact] public void MissingCoverageAndCancellationAreExplicit()
    {
        var (sim,s,_) = Setup(); var search = new PimcSearch(sim);
        var req = new PimcRequest(new(sim,s), 3,new(1),new HpEvaluator(), Aggregation:PimcAggregation.WorldMean);
        Assert.Null(search.Search(req).Recommendation);
        Assert.NotNull(search.Search(req with { Aggregation = PimcAggregation.Visits }).Recommendation);
        var r = search.Search(req, new CancellationToken(true)); Assert.True(r.Cancelled); Assert.Equal(0,r.WorldsSearched); Assert.Null(r.Recommendation);
        Assert.Null(search.Search(req with { Limits = new(0) }).Recommendation);
    }
}
