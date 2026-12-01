using SpireSim2.Core;
using SpireSim2.GameData;
using Xunit;
public class PowerTests
{
    private static (CombatSimulator sim,CombatState s,int p,int e) Setup() { var s=new CombatState(42); int p=s.CreateCreature(EntityType.Player,0,80),e=s.CreateCreature(EntityType.Enemy,0,100); var sim=new CombatSimulator(StarterData.Create()); sim.StartCombat(s); return(sim,s,p,e); }
    private static int Play(CombatSimulator sim,CombatState s,CardId card,bool up=false) { int id=s.CreateCard((int)card,PileType.Hand,up); sim.ApplyAction(s,new(ActionType.PlayCard,id)); return id; }
    [Theory]
    [InlineData(CardId.Barricade,BuffId.Barricade,3,2,1,1)]
    [InlineData(CardId.DemonForm,BuffId.DemonForm,3,3,3,4)]
    [InlineData(CardId.FeelNoPain,BuffId.FeelNoPain,1,1,3,4)]
    [InlineData(CardId.DarkEmbrace,BuffId.DarkEmbrace,2,1,1,1)]
    [InlineData(CardId.Rupture,BuffId.Rupture,1,1,1,2)]
    [InlineData(CardId.Juggernaut,BuffId.Juggernaut,2,2,6,8)]
    public void PowerVariants(CardId card,BuffId buff,int cost,int upCost,int amount,int upAmount) { foreach(bool up in new[]{false,true}) { var (sim,s,p,e)=Setup(); int id=Play(sim,s,card,up); Assert.Equal(3-(up?upCost:cost),s.Player.Energy); Assert.Equal(PileType.None,s.Card(id).Pile); Assert.Equal(0,s.Player.CardsExhaustedThisCombat); Assert.Equal(up?upAmount:amount,s.Owned(sim.FindBuff(s,p,(int)buff)).Amount); } }
    [Fact] public void UniqueAndAdditive() { var (sim,s,p,e)=Setup(); int a=sim.ApplyBuff(s,p,(int)BuffId.Barricade,1); Assert.Equal(a,sim.ApplyBuff(s,p,(int)BuffId.Barricade,1)); Assert.Single(s.Subscribers(EventType.CalculateBlockReset).ToArray()); int b=sim.ApplyBuff(s,p,(int)BuffId.DemonForm,3); Assert.Equal(b,sim.ApplyBuff(s,p,(int)BuffId.DemonForm,4)); Assert.Equal(7,s.Owned(b).Amount); Assert.Single(s.Subscribers(EventType.OnTurnStart).ToArray()); s.Creature(p).Block=10; sim.ApplyAction(s,new(ActionType.EndTurn)); Assert.Equal(4,s.Creature(p).Block); Assert.Equal(7,s.Creature(p).Strength); }
    [Fact] public void IndependentAndClone() { var data=new SpireSim2.Core.GameData(Array.Empty<(CardDefinition,CardDefinition)>(),new[]{new EnemyDefinition(0,6)},buffDefinitions:new[]{new BuffDefinition(99,BuffStackingMode.Independent)}); var sim=new CombatSimulator(data); var s=new CombatState(); int p=s.CreateCreature(EntityType.Player,0,80); int a=sim.ApplyBuff(s,p,99,2),b=sim.ApplyBuff(s,p,99,3); Assert.NotEqual(a,b); var t=s.Clone(); sim.ReduceBuff(t,a,2); Assert.False(t.IsAlive(a)); Assert.True(s.IsAlive(a)); Assert.Equal(3,t.Owned(b).Amount); }
    [Fact] public void RuptureOnlyPlayerTurn() { var (sim,s,p,e)=Setup(); Play(sim,s,CardId.Rupture,true); Play(sim,s,CardId.BloodLetting); Assert.Equal(2,s.Creature(p).Strength); sim.ApplyAction(s,new(ActionType.EndTurn)); Assert.Equal(2,s.Creature(p).Strength); Assert.Equal(71,s.Creature(p).Hp); }
    [Fact] public void NestedExhaustChainAndClone() { var (sim,s,p,e)=Setup(); sim.ApplyBuff(s,p,(int)BuffId.FeelNoPain,3); sim.ApplyBuff(s,p,(int)BuffId.DarkEmbrace,1); sim.ApplyBuff(s,p,(int)BuffId.Juggernaut,6); int c=s.CreateCard((int)CardId.Defend,PileType.Hand); for(int i=0;i<4;i++)s.CreateCard((int)CardId.Strike,PileType.Draw); Play(sim,s,CardId.BurningPact); var t=s.Clone(); sim.ApplyAction(s,new(ActionType.SelectCard,c)); sim.ApplyAction(t,new(ActionType.SelectCard,c)); Assert.Equal(3,s.Creature(p).Block); Assert.Equal(94,s.Creature(e).Hp); Assert.Equal(3,s.Pile(PileType.Hand).Length); Assert.Equal(s.Creature(e).Hp,t.Creature(e).Hp); Assert.Equal(s.Pile(PileType.Hand).ToArray(),t.Pile(PileType.Hand).ToArray()); }
    [Fact] public void RemovedBuffUnsubscribes() { var (sim,s,p,e)=Setup(); int id=sim.ApplyBuff(s,p,(int)BuffId.Juggernaut,6); sim.ReduceBuff(s,id,6); Assert.Empty(s.Subscribers(EventType.AfterBlockGained).ToArray()); Play(sim,s,CardId.Defend); Assert.Equal(100,s.Creature(e).Hp); }
    [Fact] public void PowerIsNotExhausted() { var (sim,s,p,e)=Setup(); sim.ApplyBuff(s,p,(int)BuffId.FeelNoPain,3); Play(sim,s,CardId.DarkEmbrace); Assert.Equal(0,s.Creature(p).Block); Assert.Equal(0,s.Player.CardsExhaustedThisCombat); }
}
