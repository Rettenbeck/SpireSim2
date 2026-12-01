using SpireSim2.Core;
using SpireSim2.GameData;
using Xunit;
public class IroncladBasicTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach(var id in new[]{CardId.Bash,CardId.BloodWall,CardId.Breakthrough,CardId.Headbutt,CardId.IronWave,CardId.MoltenFist,CardId.PommelStrike,CardId.ShrugItOff,CardId.SwordBoomerang,CardId.Taunt,CardId.Tremble,CardId.TwinStrike,CardId.Bludgeon,CardId.Hemokinesis,CardId.Uppercut,CardId.Whirlwind,CardId.Conflagration,CardId.Impervious,CardId.NotYet,CardId.Offering,CardId.Break})
        { yield return new object[]{id,false}; yield return new object[]{id,true}; }
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void BasicCards(CardId id,bool upgraded)
    {
        var data=StarterData.Create(); var sim=new CombatSimulator(data);
        {
            var s=new CombatState(42); int p=s.CreateCreature(EntityType.Player,0,80), enemy=s.CreateCreature(EntityType.Enemy,0,200);
            sim.StartCombat(s); s.Creature(p).Hp=50;
            int card=s.CreateCard((int)id,PileType.Hand,upgraded);
            for(int i=0;i<6;i++)s.CreateCard((int)CardId.Strike,PileType.Draw);
            int chosen=s.CreateCard((int)CardId.Defend,PileType.Discard);
            if(id==CardId.MoltenFist)s.Creature(enemy).Vulnerable=2;
            var d=data.Card((int)id,upgraded);
            sim.ApplyAction(s,new(ActionType.PlayCard,card,d.Targeting==TargetingType.Enemy?enemy:-1));
            if(id==CardId.Headbutt){Assert.Equal(DecisionType.SelectCard,s.PendingDecision.Type); sim.ApplyAction(s,new(ActionType.SelectCard,chosen)); Assert.Equal(chosen,s.Pile(PileType.Draw)[^1]);}
            int damage=id switch {CardId.Bash=>upgraded?10:8,CardId.Breakthrough=>upgraded?13:9,CardId.Headbutt=>upgraded?12:9,CardId.IronWave=>upgraded?7:5,CardId.MoltenFist=>upgraded?21:15,CardId.PommelStrike=>upgraded?10:9,CardId.SwordBoomerang=>upgraded?12:9,CardId.TwinStrike=>upgraded?14:10,CardId.Bludgeon=>upgraded?42:32,CardId.Hemokinesis=>upgraded?20:15,CardId.Uppercut=>13,CardId.Whirlwind=>upgraded?24:15,CardId.Conflagration=>upgraded?10:8,CardId.Break=>upgraded?30:20,_=>0};
            int block=id switch {CardId.BloodWall=>upgraded?20:16,CardId.IronWave=>upgraded?7:5,CardId.ShrugItOff=>upgraded?11:8,CardId.Taunt=>upgraded?7:6,CardId.Impervious=>upgraded?40:30,_=>0};
            int hp=id switch {CardId.BloodWall or CardId.Hemokinesis=>48,CardId.Breakthrough=>49,CardId.Offering=>44,CardId.NotYet=>upgraded?63:60,_=>50};
            int vuln=id switch {CardId.Bash=>upgraded?3:2,CardId.MoltenFist=>4,CardId.Taunt or CardId.Uppercut=>upgraded?2:1,CardId.Tremble=>upgraded?4:3,CardId.Break=>upgraded?7:5,_=>0};
            int draw=id switch {CardId.PommelStrike=>upgraded?2:1,CardId.ShrugItOff=>1,CardId.Offering=>upgraded?5:3,_=>0};
            Assert.Equal(200-damage,s.Creature(enemy).Hp); Assert.Equal(block,s.Creature(p).Block); Assert.Equal(hp,s.Creature(p).Hp); Assert.Equal(vuln,s.Creature(enemy).Vulnerable); Assert.Equal(id==CardId.Uppercut?(upgraded?2:1):0,s.Creature(enemy).Weak); Assert.Equal(draw,s.Pile(PileType.Hand).Length);
            Assert.Equal(id==CardId.Whirlwind?0:id==CardId.Offering?5:3-d.EnergyCost,s.Player.Energy);
            Assert.Equal(d.Exhaust?PileType.Exhaust:PileType.Discard,s.Card(card).Pile); Assert.Equal(0,s.EffectCount);
        }
    }
}
