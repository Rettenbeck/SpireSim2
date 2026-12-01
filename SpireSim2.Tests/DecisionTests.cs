using SpireSim2.Core;
using SpireSim2.GameData;
using Xunit;

public class DecisionTests
{
    private static (CombatSimulator sim, CombatState s, int p, int h, int a, int b) Setup(bool upgraded=false)
    {
        var s=new CombatState(42); int p=s.CreateCreature(EntityType.Player,0,80);
        s.CreateCreature(EntityType.Enemy,0,50);
        var sim=new CombatSimulator(StarterData.Create()); sim.StartCombat(s);
        int h=s.CreateCard((int)CardId.Hologram,PileType.Hand,upgraded);
        int a=s.CreateCard((int)CardId.Strike,PileType.Discard), b=s.CreateCard((int)CardId.Defend,PileType.Discard);
        return (sim,s,p,h,a,b);
    }
    [Fact] public void HologramPausesAndBranches()
    {
        var (sim,s,p,h,a,b)=Setup(); sim.ApplyAction(s,new(ActionType.PlayCard,h));
        Assert.Equal(3,s.Creature(p).Block); Assert.Equal(2,s.Player.Energy);
        Assert.Equal(PileType.Play,s.Card(h).Pile); Assert.Equal(DecisionType.SelectCard,s.PendingDecision.Type);
        Assert.Equal(1,s.EffectCount); Assert.False(sim.ResolveNext(s)); sim.ResolveUntilDecision(s);
        Span<CombatAction> actions=stackalloc CombatAction[1]; Assert.Equal(2,sim.GetLegalActions(s,actions));
        Assert.Equal(new CombatAction(ActionType.SelectCard,a),actions[0]);
        var left=s.Clone(); var right=s.Clone(); sim.ApplyAction(left,new(ActionType.SelectCard,a)); sim.ApplyAction(right,new(ActionType.SelectCard,b));
        Assert.Equal(PileType.Hand,left.Card(a).Pile); Assert.Equal(PileType.Discard,left.Card(b).Pile);
        Assert.Equal(PileType.Hand,right.Card(b).Pile); Assert.Equal(PileType.Discard,right.Card(a).Pile);
        Assert.Equal(PileType.Discard,left.Card(h).Pile); Assert.Equal(DecisionType.None,left.PendingDecision.Type);
        Assert.Equal(3,left.Creature(p).Block); Assert.Equal(2,left.Player.Energy); Assert.Equal(0,left.EffectCount);
        Assert.Equal(PileType.Play,s.Card(h).Pile); Assert.Equal(PileType.Discard,s.Card(a).Pile);
        left.CopyFrom(s); Assert.Equal(s.PendingDecision,left.PendingDecision); sim.ApplyAction(left,new(ActionType.SelectCard,b));
        left.CopyFrom(right); Assert.Equal(DecisionType.None,left.PendingDecision.Type);
    }
    [Fact] public void IllegalChoicesDoNotMutate()
    {
        var (sim,s,p,h,a,b)=Setup(); sim.ApplyAction(s,new(ActionType.PlayCard,h)); var pending=s.PendingDecision;
        foreach(var action in new CombatAction[]{new(ActionType.EndTurn),new(ActionType.SelectCard,h),new(ActionType.SelectCard,a,0),new(ActionType.FinishSelection),new(ActionType.PlayCard,a)})
            Assert.Throws<InvalidOperationException>(()=>sim.ApplyAction(s,action));
        Assert.Equal(pending,s.PendingDecision); Assert.Equal(1,s.EffectCount); Assert.Equal(3,s.Creature(p).Block);
    }
    [Fact] public void EmptyDiscardSkipsSelection()
    {
        var (sim,s,p,h,a,b)=Setup(true); s.MoveCard(a,PileType.Exhaust); s.MoveCard(b,PileType.Exhaust);
        sim.ApplyAction(s,new(ActionType.PlayCard,h)); Assert.Equal(5,s.Creature(p).Block);
        Assert.Equal(DecisionType.None,s.PendingDecision.Type); Assert.Equal(PileType.Discard,s.Card(h).Pile);
    }
    [Fact] public void SingleCandidateIsExplicit()
    {
        var (sim,s,p,h,a,b)=Setup(); s.MoveCard(b,PileType.Exhaust); sim.ApplyAction(s,new(ActionType.PlayCard,h));
        Assert.Equal(1,sim.GetLegalActions(s,Span<CombatAction>.Empty)); sim.ApplyAction(s,new(ActionType.SelectCard,a));
        Assert.Equal(PileType.Hand,s.Card(a).Pile);
    }
    [Theory] [InlineData(false)] [InlineData(true)] public void MultipleSelections(bool optional)
    {
        var data=new SpireSim2.Core.GameData(new[]{new CardDefinitionBuilder(CardId.Hologram).Cost(1).MoveSelectedCards(PileType.Discard,PileType.Hand,2,optional).GainBlock(4).Build()},new[]{new EnemyDefinition(0,6)});
        var (_,s,p,h,a,b)=Setup(); var sim=new CombatSimulator(data); sim.ApplyAction(s,new(ActionType.PlayCard,h));
        Assert.Equal(2,s.PendingDecision.Remaining); sim.ApplyAction(s,new(ActionType.SelectCard,a));
        Assert.Equal(1,s.PendingDecision.Remaining); Assert.False(sim.IsLegal(s,new(ActionType.SelectCard,a))); Assert.Equal(0,s.Creature(p).Block);
        sim.ApplyAction(s,optional?new(ActionType.FinishSelection):new(ActionType.SelectCard,b));
        Assert.Equal(optional?PileType.Discard:PileType.Hand,s.Card(b).Pile); Assert.Equal(4,s.Creature(p).Block); Assert.Equal(0,s.EffectCount);
    }
    [Fact] public void FullHandStopsFurtherSelections()
    {
        var data=new SpireSim2.Core.GameData(new[]{new CardDefinitionBuilder(CardId.Hologram).MoveSelectedCards(PileType.Discard,PileType.Hand,2).Build()},new[]{new EnemyDefinition(0,6)});
        var (_,s,p,h,a,b)=Setup(); for(int i=0;i<9;i++)s.CreateCard((int)CardId.Strike,PileType.Hand);
        var sim=new CombatSimulator(data); sim.ApplyAction(s,new(ActionType.PlayCard,h)); sim.ApplyAction(s,new(ActionType.SelectCard,a));
        Assert.Equal(10,s.Pile(PileType.Hand).Length); Assert.Equal(DecisionType.None,s.PendingDecision.Type); Assert.Equal(PileType.Discard,s.Card(b).Pile);
    }
}
