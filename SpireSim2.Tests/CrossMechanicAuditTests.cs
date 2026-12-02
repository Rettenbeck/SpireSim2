using SpireSim2.Core;
using SpireSim2.GameData;
using Xunit;

public class CrossMechanicAuditTests
{
    private static (CombatSimulator sim,CombatState s,int p,int enemy) Setup(int hp=200,int playerHp=80)
    {
        var s=new CombatState(42); int p=s.CreateCreature(EntityType.Player,0,playerHp), e=s.CreateCreature(EntityType.Enemy,0,hp);
        var sim=new CombatSimulator(StarterData.Create()); sim.StartCombat(s); return(sim,s,p,e);
    }
    private static int Add(CombatState s,CardId id,PileType pile=PileType.Hand)=>s.CreateCard((int)id,pile);

    [Theory]
    [InlineData(80,0,77,CombatOutcome.Victory)]
    [InlineData(1,0,0,CombatOutcome.Defeat)]
    [InlineData(1,3,1,CombatOutcome.Victory)]
    public void FatalThornsBeforeOutcome(int hp,int block,int remaining,CombatOutcome outcome)
    {
        var (sim,s,p,e)=Setup(5,hp); s.Creature(p).Block=block;
        sim.CreateOwned(s,EntityType.Buff,(int)BuffId.Thorns,e,3);
        int c=Add(s,CardId.Strike); sim.ApplyAction(s,new(ActionType.PlayCard,c,e));
        Assert.Equal(remaining,s.Creature(p).Hp); Assert.Equal(outcome,s.Outcome); Assert.False(s.IsAlive(e));
        CombatStateAudit.Validate(sim,s);
    }
    [Theory]
    [InlineData(5,0)]
    [InlineData(50,5)]
    public void DamageThenBlockStopsAtVictory(int enemyHp,int expectedBlock)
    {
        // Synthetic fixed block effect: tests ordering, not Fisticuffs' damage-dependent formula.
        var data=new SpireSim2.Core.GameData(new[]{new CardDefinitionBuilder(CardId.Strike).Type(CardType.Attack).DealDamage(6).GainBlock(5).Build()},new[]{new EnemyDefinition(0,6)},EventData.Create());
        var sim=new CombatSimulator(data); var s=new CombatState(); int p=s.CreateCreature(EntityType.Player,0,80),e=s.CreateCreature(EntityType.Enemy,0,enemyHp);
        sim.StartCombat(s); sim.CreateOwned(s,EntityType.Buff,(int)BuffId.Thorns,e,3); int c=Add(s,CardId.Strike);
        sim.ApplyAction(s,new(ActionType.PlayCard,c,e)); Assert.Equal(77,s.Creature(p).Hp); Assert.Equal(expectedBlock,s.Creature(p).Block);
    }
    [Fact] public void FatalThornsWithOtherEnemy()
    {
        var (sim,s,p,e)=Setup(5); int other=s.CreateCreature(EntityType.Enemy,0,200);
        sim.CreateOwned(s,EntityType.Buff,(int)BuffId.Thorns,e,3); int c=Add(s,CardId.Strike);
        sim.ApplyAction(s,new(ActionType.PlayCard,c,e)); Assert.Equal(77,s.Creature(p).Hp); Assert.Equal(200,s.Creature(other).Hp); Assert.Equal(CombatOutcome.Ongoing,s.Outcome);
    }
    [Fact] public void DynamicOverridesMatchPreviewAndExecution()
    {
        var (sim,s,p,e)=Setup(); int a=Add(s,CardId.BodySlam),b=Add(s,CardId.EvilEye);
        s.Attributes(a).GetOrAdd(AttributeType.AttackDamage)=13; s.Attributes(b).GetOrAdd(AttributeType.BlockValue)=9;
        s.Player.CardsExhaustedThisTurn=1; Assert.Equal(13,sim.PreviewAttackDamage(s,a));
        sim.ApplyAction(s,new(ActionType.PlayCard,a,e)); sim.ApplyAction(s,new(ActionType.PlayCard,b));
        Assert.Equal(187,s.Creature(e).Hp); Assert.Equal(18,s.Creature(p).Block);
    }
    [Fact] public void UnmovableReplayUsesSeparateCharge()
    {
        var (sim,s,p,e)=Setup(); sim.CreateOwned(s,EntityType.Buff,(int)BuffId.Unmovable,p,1);
        int c=Add(s,CardId.EvilEye); s.Player.CardsExhaustedThisTurn=1; s.Attributes(c).GetOrAdd(AttributeType.Replay)=1;
        sim.ApplyAction(s,new(ActionType.PlayCard,c)); Assert.Equal(48,s.Creature(p).Block);
        Assert.Equal(1,s.Attributes(p).GetOrDefault(AttributeType.FirstBlockUsed));
    }
    [Fact] public void PenNibAndJugglingWithReplay()
    {
        var (sim,s,p,e)=Setup(); int relic=sim.CreateOwned(s,EntityType.Relic,(int)RelicId.PenNib,p,9);
        sim.CreateOwned(s,EntityType.Buff,(int)BuffId.Juggling,p,1); s.Player.AttacksPlayedThisTurn=1;
        int c=Add(s,CardId.Strike); s.Attributes(c).GetOrAdd(AttributeType.Replay)=1;
        sim.ApplyAction(s,new(ActionType.PlayCard,c,e)); Assert.Equal(182,s.Creature(e).Hp); Assert.Equal(1,s.Owned(relic).Amount);
        Assert.Equal(3,s.Player.AttacksPlayedThisTurn); Assert.Single(s.Pile(PileType.Hand).ToArray());
    }
    [Fact] public void JuggernautDoesNotTriggerThorns()
    {
        var (sim,s,p,e)=Setup(); sim.CreateOwned(s,EntityType.Buff,(int)BuffId.Thorns,e,3);
        sim.CreateOwned(s,EntityType.Buff,(int)BuffId.Juggernaut,p,6);
        sim.ApplyAction(s,new(ActionType.PlayCard,Add(s,CardId.Defend)));
        Assert.Equal(80,s.Creature(p).Hp); Assert.Equal(5,s.Creature(p).Block); Assert.Equal(194,s.Creature(e).Hp);
    }
    [Fact] public void PillageContinuesAfterHellraiserAutoplay()
    {
        var (sim,s,p,e)=Setup(); sim.CreateOwned(s,EntityType.Buff,(int)BuffId.Hellraiser,p,1);
        int skill=Add(s,CardId.Defend,PileType.Draw), attack=Add(s,CardId.Strike,PileType.Draw);
        sim.ApplyAction(s,new(ActionType.PlayCard,Add(s,CardId.Pillage),e));
        Assert.Equal(188,s.Creature(e).Hp); Assert.Equal(PileType.Discard,s.Card(attack).Pile); Assert.Equal(PileType.Hand,s.Card(skill).Pile);
    }
}
