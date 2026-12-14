using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class PimcPolicyTests
{
    [Fact] public void PendingBurningPactSamplesPreserveContinuation()
    {
        var sim = new CombatSimulator(StarterData.Create()); var s = new CombatState(42);
        s.CreateCreature(EntityType.Player,0,80); s.CreateCreature(EntityType.Enemy,0,40); sim.StartCombat(s);
        int pact = s.CreateCard((int)CardId.BurningPact,PileType.Hand);
        int defend = s.CreateCard((int)CardId.Defend,PileType.Hand);
        foreach (var id in new[] {CardId.Strike,CardId.Bash,CardId.Defend}) s.CreateCard((int)id,PileType.Draw);
        sim.ApplyAction(s,new(ActionType.PlayCard,pact));
        Assert.Equal(DecisionType.SelectCard,s.PendingDecision.Type);
        var before = s.Clone(); var other = s.Clone(); int bottom = other.Pile(PileType.Draw)[0];
        other.MoveCard(bottom,PileType.None); other.MoveCard(bottom,PileType.Draw); other.DeckRng = new Pcg32(99,1);
        var obs = new CombatObservation(sim,s); var obs2 = new CombatObservation(sim,other);
        for (ulong seed=0;seed<8;seed++)
        {
            var sample = obs.Sample(seed); CombatStateAudit.Equal(sample,obs2.Sample(seed));
            Assert.Equal(s.PendingDecision,sample.PendingDecision); Assert.Equal(s.Effects.ToArray(),sample.Effects.ToArray());
            Assert.Equal(new[]{new CombatAction(ActionType.SelectCard,defend)},obs.LegalActions.ToArray());
            sim.ApplyAction(sample,new(ActionType.SelectCard,defend));
            Assert.Equal(PileType.Exhaust,sample.Card(defend).Pile); Assert.Equal(2,sample.Pile(PileType.Hand).Length);
            Assert.Equal(DecisionType.None,sample.PendingDecision.Type); Assert.Equal(0,sample.EffectCount);
        }
        CombatStateAudit.Equal(before,s);
    }
    [Fact] public void FullPolicyHandlesPendingRootAndPreservesActualState()
    {
        var sim = new CombatSimulator(StarterData.Create()); var s = new CombatState(42);
        s.CreateCreature(EntityType.Player,0,1); s.CreateCreature(EntityType.Enemy,0,6); sim.StartCombat(s);
        int pact = s.CreateCard((int)CardId.BurningPact,PileType.Hand);
        s.CreateCard((int)CardId.Defend,PileType.Hand); s.CreateCard((int)CardId.Strike,PileType.Draw);
        sim.ApplyAction(s,new(ActionType.PlayCard,pact)); var before = s.Clone();
        foreach (var mode in new[]{EvaluationMode.Visits,EvaluationMode.WorldMean})
        {
            var r = new PimcPolicyEvaluation(sim).Run(s,mode,3,100,123);
            Assert.Equal(PolicyOutcome.Victory,r.Outcome); Assert.Equal(1d,r.Fitness!.Value);
            Assert.Equal(2,r.Actions); Assert.Equal(1,r.PendingSearches); Assert.Equal(6L,r.CompleteWorlds);
            Assert.Equal(600L,r.CompletedIterations); Assert.Equal(0,r.MissingCoverage);
        }
        CombatStateAudit.Equal(before,s);
    }
    [Fact] public void MissingRecommendationAndActionLimitAreNotDefeats()
    {
        var sim = new CombatSimulator(StarterData.Create()); var s = new CombatState(42);
        s.CreateCreature(EntityType.Player,0,1); s.CreateCreature(EntityType.Enemy,0,6); sim.StartCombat(s);
        s.CreateCard((int)CardId.Strike,PileType.Hand); var before = s.Clone();
        var runner = new PimcPolicyEvaluation(sim);
        var r = runner.Run(s,EvaluationMode.WorldMean,2,1,123);
        Assert.Equal(PolicyOutcome.MissingRecommendation,r.Outcome); Assert.Null(r.Fitness); Assert.Equal(1,r.MissingCoverage);
        r = runner.Run(s,EvaluationMode.Visits,2,100,123,0);
        Assert.Equal(PolicyOutcome.ActionLimit,r.Outcome); Assert.Null(r.Fitness); Assert.Equal(0,r.Searches);
        CombatStateAudit.Equal(before,s);
    }
}
