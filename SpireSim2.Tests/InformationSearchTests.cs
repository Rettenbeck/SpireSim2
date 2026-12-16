using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class InformationSearchTests
{
    private static (CombatSimulator sim, CombatState s) Setup(int hp = 80, int enemyHp = 40)
    {
        var sim = new CombatSimulator(StarterData.Create()); var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, hp); s.CreateCreature(EntityType.Enemy, 0, enemyHp);
        sim.StartCombat(s); return (sim, s);
    }
    [Fact] public void KeyIgnoresHiddenOrderAndRngButDistinguishesReveals()
    {
        var (sim,s) = Setup();
        s.CreateCard((int)CardId.Strike, PileType.Draw);
        s.CreateCard((int)CardId.Defend, PileType.Draw);
        var other = s.Clone(); int id = other.Pile(PileType.Draw)[0];
        other.MoveCard(id, PileType.None); other.MoveCard(id, PileType.Draw);
        other.DeckRng = new Pcg32(77,1); other.EnemyRng = new Pcg32(77,2); other.EffectRng = new Pcg32(77,3);
        Assert.Equal(InformationKey.Create(s), InformationKey.Create(other));
        s.DrawTop(); other.DrawTop(); Assert.NotEqual(InformationKey.Create(s), InformationKey.Create(other));
    }
    [Fact] public void KeyDistinguishesVisibleCountersAndAttributes()
    {
        var (_,s) = Setup(); var other = s.Clone(); other.Player.Energy++;
        Assert.NotEqual(InformationKey.Create(s), InformationKey.Create(other));
        other.CopyFrom(s); other.Attributes(other.PlayerId).GetOrAdd(AttributeType.Thorns) = 0;
        Assert.NotEqual(InformationKey.Create(s), InformationKey.Create(other));
    }
    [Fact] public void UniqueOptimumAndAccounting()
    {
        var (sim,s) = Setup(1,6); int card = s.CreateCard((int)CardId.Strike, PileType.Hand);
        var before = s.Clone(); var search = new InformationSetMonteCarloTreeSearch(sim);
        foreach (bool mean in new[]{false,true})
        {
            var r = search.Search(new(new CombatObservation(sim,s),new(600),new HpEvaluator(),RecommendByMean:mean));
            Assert.Equal(new CombatAction(ActionType.PlayCard,card,s.EnemyIds[0]),r.Recommendation!.Value);
            Assert.Equal(600,r.CompletedIterations); Assert.Equal(600,r.RootActions.Sum(a=>a.Visits));
            Assert.Equal(600,r.Wins+r.Losses); Assert.Equal(600L,r.Actions);
            Assert.Equal(1d,r.MeanFitness!.Value); Assert.Equal(0,r.IncompleteIterations);
        }
        CombatStateAudit.Equal(before,s);
    }
    [Fact] public void HiddenWorldDoesNotChangeSearchStatistics()
    {
        var (sim,s) = Setup(); s.CreateCard((int)CardId.Strike,PileType.Hand);
        s.CreateCard((int)CardId.Strike,PileType.Draw); s.CreateCard((int)CardId.Defend,PileType.Draw);
        var other=s.Clone(); int id=other.Pile(PileType.Draw)[0]; other.MoveCard(id,PileType.None); other.MoveCard(id,PileType.Draw);
        other.DeckRng=new Pcg32(99,1); other.EffectRng=new Pcg32(99,3);
        var search=new InformationSetMonteCarloTreeSearch(sim);
        var a=search.Search(new(new CombatObservation(sim,s),new(200),new HpEvaluator()));
        var b=search.Search(new(new CombatObservation(sim,other),new(200),new HpEvaluator()));
        Assert.Equal(a.RootActions,b.RootActions); Assert.Equal(a.Recommendation,b.Recommendation);
        Assert.Equal(a.Nodes,b.Nodes); Assert.Equal(a.Actions,b.Actions); Assert.Equal(200,a.CompletedIterations);
        Assert.True(a.Nodes>1);
    }
    [Fact] public void PendingRootCanPlanThroughRevealedCard()
    {
        var (sim,s)=Setup(1,6);
        int pact=s.CreateCard((int)CardId.BurningPact,PileType.Hand);
        int defend=s.CreateCard((int)CardId.Defend,PileType.Hand);
        s.CreateCard((int)CardId.Strike,PileType.Draw);
        sim.ApplyAction(s,new(ActionType.PlayCard,pact));
        var before=s.Clone(); Assert.True(InformationKey.Supports(s));
        var r=new InformationSetMonteCarloTreeSearch(sim).Search(new(new CombatObservation(sim,s),new(200),new HpEvaluator()));
        Assert.Equal(new CombatAction(ActionType.SelectCard,defend),r.Recommendation!.Value);
        Assert.Equal(200,r.CompletedIterations); Assert.True(r.Nodes>1); Assert.True(r.Wins>0);
        CombatStateAudit.Equal(before,s);
    }
    [Fact] public void IncompleteSamplesDoNotReceiveVisits()
    {
        var (sim,s)=Setup(); var search=new InformationSetMonteCarloTreeSearch(sim);
        var request=new InformationSearchRequest(new CombatObservation(sim,s),new(10,MaxTrajectoryActions:1),new HpEvaluator());
        var r=search.Search(request); Assert.Equal(MctsStopReason.TrajectoryLimit,r.StopReason);
        Assert.Equal(1,r.IncompleteIterations); Assert.Equal(0,r.CompletedIterations); Assert.Null(r.Recommendation);
        Assert.All(r.RootActions,a=>Assert.Equal(0,a.Visits));
        var cancelled=search.Search(request,new CancellationToken(true)); Assert.Equal(MctsStopReason.Cancelled,cancelled.StopReason);
        Assert.Equal(0L,cancelled.Actions);
    }
}
