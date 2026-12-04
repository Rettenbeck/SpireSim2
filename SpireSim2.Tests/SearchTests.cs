using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class SearchTests
{
    private static (CombatSimulator sim, CombatState state, int strike, int enemy) Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, 1);
        int e = s.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(s);
        int c = s.CreateCard((int)CardId.Strike, PileType.Hand);
        return (sim,s,c,e);
    }
    [Fact] public void FindsProvenVictoryWithoutMutatingRoot()
    {
        var (sim,s,c,e) = Setup();
        var result = new DepthFirstSearch(sim).Search(new(s,new(4),new HpEvaluator()));
        Assert.Equal(SearchStatus.Optimal,result.Status);
        Assert.Equal(1d,result.Fitness!.Value);
        Assert.Equal(new CombatAction(ActionType.PlayCard,c,e),Assert.Single(result.Path));
        Assert.Equal(CombatOutcome.Ongoing,s.Outcome);
        Assert.Equal(PileType.Hand,s.Card(c).Pile);
        Assert.Equal(6,s.Creature(e).Hp);
        Assert.Equal(2L,result.Actions);
        Assert.Equal(2L,result.TerminalNodes);
        var replay = s.Clone();
        foreach(var a in result.Path) sim.ApplyAction(replay,a);
        Assert.Equal(CombatOutcome.Victory,replay.Outcome);
    }
    [Fact] public void ActionBudgetDoesNotClaimOptimality()
    {
        var (sim,s,_,_) = Setup();
        var r = new DepthFirstSearch(sim).Search(new(s,new(4,1),new HpEvaluator()));
        Assert.Equal(SearchStatus.BestFound,r.Status);
        Assert.Equal(-1d,r.Fitness!.Value);
        Assert.True(r.BudgetStopped);
    }
    [Fact] public void DepthLimitIsNotDefeat()
    {
        var (sim,s,_,_) = Setup();
        var r = new DepthFirstSearch(sim).Search(new(s,new(0),new HpEvaluator()));
        Assert.Equal(SearchStatus.NoTerminalFound,r.Status);
        Assert.Null(r.Fitness);
        Assert.Equal(1L,r.DepthCutoffs);
    }
    [Fact] public void CancellationReturnsNoFabricatedResult()
    {
        var (sim,s,_,_) = Setup();
        var r = new DepthFirstSearch(sim).Search(new(s,new(4),new HpEvaluator()),new CancellationToken(true));
        Assert.Equal(SearchStatus.NoTerminalFound,r.Status);
        Assert.True(r.BudgetStopped);
        Assert.Equal(0L,r.Actions);
    }
    [Fact] public void TerminalRootNeedsNoActions()
    {
        var (sim,s,c,e) = Setup();
        sim.ApplyAction(s,new(ActionType.PlayCard,c,e));
        var r = new DepthFirstSearch(sim).Search(new(s,new(0,0),new HpEvaluator()));
        Assert.Equal(SearchStatus.Optimal,r.Status);
        Assert.Empty(r.Path);
        Assert.Equal(1d,r.Fitness!.Value);
    }
    [Fact] public void RepeatedSearchIsDeterministic()
    {
        var (sim,s,_,_) = Setup();
        var search = new DepthFirstSearch(sim);
        var request = new SearchRequest(s,new(4),new HpEvaluator());
        var a = search.Search(request); var b = search.Search(request);
        Assert.Equal(a.Path,b.Path); Assert.Equal(a.Fitness,b.Fitness); Assert.Equal(a.Nodes,b.Nodes);
    }
}
