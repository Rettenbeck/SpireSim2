using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class MctsDiagnosticTests
{
    [Fact] public void CapturePreservesBaselineAndReplaysExactOptimum()
    {
        var sim=new CombatSimulator(StarterData.Create()); var root=new CombatState(42);
        root.CreateCreature(EntityType.Player,0,1); root.CreateCreature(EntityType.Enemy,0,12);
        sim.StartCombat(root); root.CreateCard((int)CardId.Strike,PileType.Hand); root.CreateCard((int)CardId.Strike,PileType.Hand);
        var snapshot=root.Clone(); var eval=new HpEvaluator(); var search=new MonteCarloTreeSearch(sim);
        var req=new MctsRequest(root,new(600),eval,9);
        var a=search.Search(req); var b=search.Search(req with { CaptureBest=true });
        Assert.Equal(a.RootActions,b.RootActions); Assert.Equal(a.Recommendation,b.Recommendation); Assert.Equal(a.Actions,b.Actions);
        var exact=new DepthFirstSearch(sim).Search(new(root,new(16),eval));
        Assert.Equal(SearchStatus.Optimal,exact.Status); Assert.Equal(exact.Fitness,b.BestFitness);
        var replay=root.Clone(); foreach(var action in b.BestPath) sim.ApplyAction(replay,action);
        Assert.Equal(CombatOutcome.Victory,replay.Outcome); Assert.Equal(b.BestFitness!.Value,eval.Evaluate(replay,1));
        CombatStateAudit.Equal(snapshot,root);
    }
    [Fact] public void BestFitnessIsMonotonicForFixedSeedAndNoCutoffs()
    {
        var sim=new CombatSimulator(StarterData.Create()); var root=new CombatState(42);
        root.CreateCreature(EntityType.Player,0,1); root.CreateCreature(EntityType.Enemy,0,12);
        sim.StartCombat(root); root.CreateCard((int)CardId.Strike,PileType.Hand); root.CreateCard((int)CardId.Strike,PileType.Hand);
        var search=new MonteCarloTreeSearch(sim); var eval=new HpEvaluator(); double best=-1;
        foreach(int budget in new[] {1,10,100,600}) {
            var r=search.Search(new(root,new(budget),eval,9,true));
            Assert.Equal(budget,r.CompletedIterations); Assert.True(r.BestFitness.HasValue && r.BestFitness.Value>=best); best=r.BestFitness!.Value;
        }
        var cutoff=search.Search(new(root,new(1,MaxActions:0),eval,9,true)); Assert.Null(cutoff.BestFitness); Assert.Empty(cutoff.BestPath);
    }
}
