using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class InformationPolicyTests
{
    [Theory]
    [InlineData(EvaluationMode.InformationVisits)]
    [InlineData(EvaluationMode.InformationMean)]
    public void FullPolicyReplansAtPendingDecision(EvaluationMode mode)
    {
        var sim = new CombatSimulator(StarterData.Create()); var s = new CombatState(42);
        s.CreateCreature(EntityType.Player,0,1); s.CreateCreature(EntityType.Enemy,0,6); sim.StartCombat(s);
        int pact = s.CreateCard((int)CardId.BurningPact,PileType.Hand);
        s.CreateCard((int)CardId.Defend,PileType.Hand); s.CreateCard((int)CardId.Strike,PileType.Draw);
        sim.ApplyAction(s,new(ActionType.PlayCard,pact)); var before = s.Clone();
        var r = new PimcPolicyEvaluation(sim).Run(s,mode,1,100,123);
        Assert.Equal(PolicyOutcome.Victory,r.Outcome); Assert.Equal(1d,r.Fitness!.Value);
        Assert.Equal(2,r.Actions); Assert.Equal(2,r.Searches); Assert.Equal(1,r.PendingSearches);
        Assert.Equal(200L,r.CompletedIterations); Assert.Equal(200L,r.WorldsSearched);
        Assert.Equal(200L,r.CompleteWorlds); Assert.Equal(0,r.BudgetStops);
        Assert.Equal(0,r.MissingCoverage); Assert.True(r.InformationNodes >= 3);
        CombatStateAudit.Equal(before,s);
    }

    [Fact] public void EmptyBudgetAndActionLimitAreNotDefeats()
    {
        var sim = new CombatSimulator(StarterData.Create()); var s = new CombatState(42);
        s.CreateCreature(EntityType.Player,0,1); s.CreateCreature(EntityType.Enemy,0,6); sim.StartCombat(s);
        s.CreateCard((int)CardId.Strike,PileType.Hand); var before = s.Clone();
        var runner = new PimcPolicyEvaluation(sim);
        foreach (var mode in new[]{EvaluationMode.InformationVisits,EvaluationMode.InformationMean})
        {
            var r = runner.Run(s,mode,1,0,123);
            Assert.Equal(PolicyOutcome.MissingRecommendation,r.Outcome); Assert.Null(r.Fitness);
            Assert.Equal(0L,r.CompletedIterations); Assert.Equal(1,r.MissingCoverage);
            r = runner.Run(s,mode,1,100,123,0);
            Assert.Equal(PolicyOutcome.ActionLimit,r.Outcome); Assert.Null(r.Fitness); Assert.Equal(0,r.Searches);
            Assert.Throws<ArgumentException>(() => runner.Run(s,mode,2,100,123));
        }
        CombatStateAudit.Equal(before,s);
    }
}
