using SpireSim2.Core;
using SpireSim2.GameData;
using Xunit;
public class IroncladDynamicTests {
    [Theory]
    [InlineData(CardId.BodySlam,12,12,12,12)]
    [InlineData(CardId.PerfectedStrike,12,15,12,12)]
    [InlineData(CardId.AshenStrike,9,10,12,12)]
    [InlineData(CardId.Bully,12,15,12,12)]
    [InlineData(CardId.SetupStrike,7,9,12,12)]
    [InlineData(CardId.Mangle,20,26,12,12)]
    [InlineData(CardId.Dismantle,24,30,12,12)]
    [InlineData(CardId.EvilEye,0,0,28,34)]
    [InlineData(CardId.ExpectAFight,0,0,27,28)]
    [InlineData(CardId.Rage,0,0,18,22)]
    [InlineData(CardId.Spite,10,15,12,12)]
    [InlineData(CardId.Stomp,12,15,12,12)]
    [InlineData(CardId.TearAsunder,15,21,12,12)]
    [InlineData(CardId.ForgottenRitual,0,0,12,12)]
    public void DynamicCards(CardId id,int damage,int upgradedDamage,int block,int upgradedBlock) {
        foreach(bool upgraded in new[]{false,true}) {
            var sim=new CombatSimulator(StarterData.Create()); var s=new CombatState(); int p=s.CreateCreature(EntityType.Player,0,80), enemy=s.CreateCreature(EntityType.Enemy,0,200); sim.StartCombat(s);
            s.Creature(p).Block=12; s.Player.AttacksPlayedThisTurn=2; s.Player.HpLossEventsThisTurn=1; s.Player.HpLossEventsThisCombat=2;
            s.CreateCard((int)CardId.Strike,PileType.Exhaust); s.CreateCard((int)CardId.PommelStrike,PileType.Discard);
            if(id is CardId.Bully or CardId.Dismantle)s.Creature(enemy).Vulnerable=2;
            int card=s.CreateCard((int)id,PileType.Hand,upgraded); var d=sim.GetCardDefinition(s,card);
            sim.ApplyAction(s,new(ActionType.PlayCard,card,d.Targeting==TargetingType.Enemy?enemy:-1));
            Assert.Equal(200-(upgraded?upgradedDamage:damage),s.Creature(enemy).Hp); Assert.Equal(upgraded?upgradedBlock:block,s.Creature(p).Block);
            if(id==CardId.SetupStrike)Assert.Equal(upgraded?4:3,s.Creature(p).Strength);
            if(id==CardId.Mangle)Assert.Equal(upgraded?-15:-10,s.Creature(enemy).Strength);
            if(id==CardId.Stomp)Assert.Equal(2,s.Player.Energy);
            if(id==CardId.ForgottenRitual)Assert.Equal(upgraded?6:5,s.Player.Energy);
        }
    }
    [Fact] public void RitualAndCounters() {
        var sim=new CombatSimulator(StarterData.Create()); var s=new CombatState(); int p=s.CreateCreature(EntityType.Player,0,80), enemy=s.CreateCreature(EntityType.Enemy,0,200); sim.StartCombat(s);
        int ritual=s.CreateCard((int)CardId.ForgottenRitual,PileType.Hand), offering=s.CreateCard((int)CardId.Offering,PileType.Hand);
        var action=new CombatAction(ActionType.PlayCard,ritual); Assert.False(sim.IsLegal(s,action));
        sim.ApplyAction(s,new(ActionType.PlayCard,offering)); Assert.True(sim.IsLegal(s,action)); Assert.Equal(1,s.Player.HpLossEventsThisCombat); Assert.Equal(1,s.Player.CardsExhaustedThisTurn);
        var clone=s.Clone(); sim.ApplyAction(clone,action); Assert.Equal(2,clone.Player.CardsExhaustedThisCombat); Assert.Equal(1,s.Player.CardsExhaustedThisCombat);
        sim.ApplyAction(s,new(ActionType.EndTurn)); Assert.Equal(0,s.Player.CardsExhaustedThisTurn); Assert.Equal(0,s.Player.HpLossEventsThisTurn); Assert.Equal(2,s.Player.HpLossEventsThisCombat);
    }
    [Fact] public void TemporaryStrengthExpires() {
        var sim=new CombatSimulator(StarterData.Create()); var s=new CombatState(); int p=s.CreateCreature(EntityType.Player,0,80), enemy=s.CreateCreature(EntityType.Enemy,0,200); sim.StartCombat(s);
        int setup=s.CreateCard((int)CardId.SetupStrike,PileType.Hand), mangle=s.CreateCard((int)CardId.Mangle,PileType.Hand); s.Player.Energy=4;
        sim.ApplyAction(s,new(ActionType.PlayCard,setup,enemy)); sim.ApplyAction(s,new(ActionType.PlayCard,mangle,enemy));
        var clone=s.Clone(); sim.ApplyAction(clone,new(ActionType.EndTurn)); Assert.Equal(80,clone.Creature(p).Hp); Assert.Equal(0,clone.Creature(p).Strength); Assert.Equal(0,clone.Creature(enemy).Strength); Assert.Equal(3,s.Creature(p).Strength);
    }
    [Fact] public void PerfectedStrikeTracksBothTransformationDirections() {
        var sim=new CombatSimulator(StarterData.Create()); var s=new CombatState(); s.CreateCreature(EntityType.Player,0,80); int enemy=s.CreateCreature(EntityType.Enemy,0,200); sim.StartCombat(s);
        int card=s.CreateCard((int)CardId.PerfectedStrike,PileType.Hand), strike=s.CreateCard((int)CardId.Strike,PileType.Exhaust), defend=s.CreateCard((int)CardId.Defend,PileType.Draw);
        var original=s.Clone(); sim.TransformCard(s,strike,CardId.Defend); var removed=s.Clone(); sim.TransformCard(s,defend,CardId.Strike); s.CreateCard((int)CardId.Strike,PileType.Discard);
        var action=new CombatAction(ActionType.PlayCard,card,enemy); sim.ApplyAction(original,action); sim.ApplyAction(removed,action); sim.ApplyAction(s,action);
        Assert.Equal(190,original.Creature(enemy).Hp); Assert.Equal(192,removed.Creature(enemy).Hp); Assert.Equal(188,s.Creature(enemy).Hp);
    }
}
