using SpireSim2.Core;
using SpireSim2.GameData;
using Xunit;

public class EffectOrderAuditTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExhaustReactionPrecedesNextSelection(bool optional)
    {
        var data=new SpireSim2.Core.GameData(new[]{
            new CardDefinitionBuilder(CardId.Hologram).MoveSelectedCards(PileType.Hand,PileType.Exhaust,2,optional).Build(),
            new CardDefinitionBuilder(CardId.Strike).Build(),
            new CardDefinitionBuilder(CardId.Defend).Build()},new[]{new EnemyDefinition(0,6)},
            new[]{new EventDefinition(EntityType.Relic,100,new EventBinding(EventType.AfterCardExhausted,
                static (sim,s,id,e)=>sim.Enqueue(s,new(EffectType.DrawCards,id,-1,1))))});
        var sim=new CombatSimulator(data); var s=new CombatState(42);
        int p=s.CreateCreature(EntityType.Player,0,80); s.CreateCreature(EntityType.Enemy,0,50);
        sim.StartCombat(s); sim.CreateOwned(s,EntityType.Relic,100,p);
        int source=s.CreateCard((int)CardId.Hologram,PileType.Hand);
        int first=s.CreateCard((int)CardId.Strike,PileType.Hand);
        int drawn=s.CreateCard((int)CardId.Defend,PileType.Draw);
        sim.ApplyAction(s,new(ActionType.PlayCard,source));
        sim.ApplyAction(s,new(ActionType.SelectCard,first));
        Assert.Equal(PileType.Hand,s.Card(drawn).Pile);
        Assert.Equal(DecisionType.SelectCard,s.PendingDecision.Type);
        Assert.Equal(1,s.PendingDecision.Remaining);
        Assert.True(sim.IsLegal(s,new(ActionType.SelectCard,drawn)));
        var copy=s.Clone();
        sim.ApplyAction(s,new(ActionType.SelectCard,drawn));
        sim.ApplyAction(copy,new(ActionType.SelectCard,drawn));
        Assert.Equal(PileType.Exhaust,s.Card(drawn).Pile);
        Assert.Equal(PileType.Discard,s.Card(source).Pile);
        CombatStateAudit.Equal(s,copy);
    }

    [Fact]
    public void NewListenerExcludedFromAlreadyEmittedEvent()
    {
        var data=new SpireSim2.Core.GameData(new[]{new CardDefinitionBuilder(CardId.Defend).Build()},
            new[]{new EnemyDefinition(0,6)},new[]{
            new EventDefinition(EntityType.Relic,100,new EventBinding(EventType.AfterCardPlayed,static (sim,s,id,e)=>{
                if(s.Owned(id).Amount==0) { s.Owned(id).Amount=1; sim.CreateOwned(s,EntityType.Relic,101,s.PlayerId); }
            })),
            new EventDefinition(EntityType.Relic,101,new EventBinding(EventType.AfterCardPlayed,static (sim,s,id,e)=>sim.Enqueue(s,new(EffectType.GainEnergy,id,-1,2))))});
        var sim=new CombatSimulator(data); var s=new CombatState();
        int p=s.CreateCreature(EntityType.Player,0,80); s.CreateCreature(EntityType.Enemy,0,50);
        sim.StartCombat(s); sim.CreateOwned(s,EntityType.Relic,100,p,0);
        int a=s.CreateCard((int)CardId.Defend,PileType.Hand), b=s.CreateCard((int)CardId.Defend,PileType.Hand);
        int energy=s.Player.Energy;
        sim.ApplyAction(s,new(ActionType.PlayCard,a)); Assert.Equal(energy,s.Player.Energy);
        sim.ApplyAction(s,new(ActionType.PlayCard,b)); Assert.Equal(energy+2,s.Player.Energy);
    }

    [Fact]
    public void CascadeFinalizesFirstCardBeforeSecondDraw()
    {
        var s=new CombatState(42); s.CreateCreature(EntityType.Player,0,80); int enemy=s.CreateCreature(EntityType.Enemy,0,200);
        var sim=new CombatSimulator(StarterData.Create()); sim.StartCombat(s); s.Player.Energy=2;
        int second=s.CreateCard((int)CardId.ShrugItOff,PileType.Draw);
        int first=s.CreateCard((int)CardId.Strike,PileType.Draw);
        int cascade=s.CreateCard((int)CardId.Cascade,PileType.Hand);
        sim.ApplyAction(s,new(ActionType.PlayCard,cascade));
        Assert.Equal(194,s.Creature(enemy).Hp);
        Assert.Equal(PileType.Hand,s.Card(first).Pile);
        Assert.Equal(PileType.Discard,s.Card(second).Pile);
        Assert.Equal(PileType.Discard,s.Card(cascade).Pile);
        CombatStateAudit.Validate(sim,s);
    }
    [Fact]
    public void ReplayKeepsDeadTargetAndStillExecutesUntargetedBlock()
    {
        var s=new CombatState(42); int p=s.CreateCreature(EntityType.Player,0,80);
        int target=s.CreateCreature(EntityType.Enemy,0,5), other=s.CreateCreature(EntityType.Enemy,0,200);
        var sim=new CombatSimulator(StarterData.Create()); sim.StartCombat(s);
        int card=s.CreateCard((int)CardId.IronWave,PileType.Hand);
        s.Attributes(card).GetOrAdd(AttributeType.Replay)=1;
        sim.ApplyAction(s,new(ActionType.PlayCard,card,target));
        Assert.False(s.IsAlive(target)); Assert.Equal(200,s.Creature(other).Hp);
        Assert.Equal(10,s.Creature(p).Block); Assert.Equal(2,s.Player.AttacksPlayedThisTurn);
        Assert.Equal(PileType.Discard,s.Card(card).Pile);
        CombatStateAudit.Validate(sim,s);
    }
}
