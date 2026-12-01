using SpireSim2.Core;
namespace SpireSim2.GameData;
public static class StarterData
{
    public static SpireSim2.Core.GameData Create()=>new(new[] {
        new CardDefinitionBuilder(CardId.Strike).Type(CardType.Attack).Cost(1).DealDamage(6,9).Build(),
        new CardDefinitionBuilder(CardId.Defend).Type(CardType.Skill).Cost(1).GainBlock(5,8).Build(),
        new CardDefinitionBuilder(CardId.Bash).Type(CardType.Attack).Cost(2).DealDamage(8,10).ApplyVulnerable(2,3).Build(),
        new CardDefinitionBuilder(CardId.Hologram).Type(CardType.Skill).Cost(1).GainBlock(3,5).MoveSelectedCards(PileType.Discard,PileType.Hand).Build(),
        new CardDefinitionBuilder(CardId.Thunderclap).Type(CardType.Attack).Cost(1).Target(TargetingType.AllEnemies).DealDamage(4,7).ApplyVulnerable(1).Build(),
        new CardDefinitionBuilder(CardId.BloodLetting).Type(CardType.Skill).Cost(0).LoseHp(3).GainEnergy(2,3).Build(),
        new CardDefinitionBuilder(CardId.Neutralize).Type(CardType.Attack).Cost(0).DealDamage(3,4).ApplyWeak(1,2).Build(),
        new CardDefinitionBuilder(CardId.Venerate).Type(CardType.Skill).Cost(1).GainStars(2,3).Build(),
        new CardDefinitionBuilder(CardId.FallingStar).Type(CardType.Attack).Cost(0).StarCost(2).DealDamage(8,12).ApplyWeak(1).ApplyVulnerable(1).Build(),
        new CardDefinitionBuilder(CardId.AstralPulse).Type(CardType.Attack).Cost(0).StarCost(3).MultiHit(6,2,8,2,TargetingType.AllEnemies).Build(),
        new CardDefinitionBuilder(CardId.CelestialMight).Type(CardType.Attack).Cost(2).MultiHit(6,3,6,4).Build(),
        new CardDefinitionBuilder(CardId.CloakOfStars).Type(CardType.Skill).Cost(0).StarCost(1).GainBlock(7,10).Build(),
        new CardDefinitionBuilder(CardId.CollisionCourse).Type(CardType.Attack).Cost(0).DealDamage(11,15).CreateCard(CardId.Debris).Build(),
        new CardDefinitionBuilder(CardId.KnowThyPlace).Type(CardType.Skill).Cost(0).ApplyWeak(1).ApplyVulnerable(1).Exhaust(true,false).Build(),
        new CardDefinitionBuilder(CardId.Stardust).Type(CardType.Attack).Cost(0).XCost(true).MultiHitX(5,7,TargetingType.RandomEnemy).Build(),
        new CardDefinitionBuilder(CardId.SovereignBlade).Type(CardType.Attack).Cost(2,1).DealDamage(10).Retain().Build(),
        new CardDefinitionBuilder(CardId.MinionStrike).Type(CardType.Attack).Cost(0).DealDamage(6,9).DrawCards(1).Exhaust().Build(),
        new CardDefinitionBuilder(CardId.Debris).Type(CardType.Skill).Cost(1).Exhaust().Build()
    }.Concat(IroncladData.Create()).Concat(IroncladDynamicData.Create()).Concat(IroncladManipulationData.Create()).Concat(IroncladPowerData.Cards()).Concat(ComplexPowerData.Cards()).Concat(AutoPlayData.Cards()).Concat(FinalIroncladData.Cards()),new[]{new EnemyDefinition(0,6)},EventData.Create().Concat(IroncladPowerData.Events()).Concat(ComplexPowerData.Events()).Concat(AutoPlayData.Events()).Concat(FinalIroncladData.Events()),IroncladDynamicData.Handlers().Concat(IroncladManipulationData.Handlers()).Concat(AutoPlayData.Handlers()).Concat(FinalIroncladData.Handlers()),IroncladPowerData.Buffs(),new[]{new KeyValuePair<int,CardId[]>(0,new CardId[]{CardId.Anger,CardId.Armaments,CardId.BloodWall,CardId.BodySlam,CardId.Breakthrough,CardId.Cinder,CardId.Havoc,CardId.Headbutt,CardId.IronWave,CardId.MoltenFist,CardId.PerfectedStrike,CardId.PommelStrike,CardId.SetupStrike,CardId.ShrugItOff,CardId.SwordBoomerang,CardId.Taunt,CardId.Thunderclap,CardId.Tremble,CardId.TrueGrit,CardId.TwinStrike,CardId.AshenStrike,CardId.BattleTrance,CardId.BloodLetting,CardId.Bludgeon,CardId.Bully,CardId.BurningPact,CardId.Colossus,CardId.Cruelty,CardId.Dismantle,CardId.DrumOfBattle,CardId.EvilEye,CardId.ExpectAFight,CardId.FeelNoPain,CardId.FightMe,CardId.FlameBarrier,CardId.ForgottenRitual,CardId.Hemokinesis,CardId.HowlFromBeyond,CardId.InfernalBlade,CardId.Inferno,CardId.Inflame,CardId.Juggling,CardId.Pillage,CardId.Rage,CardId.Rampage,CardId.Rupture,CardId.SecondWind,CardId.Spite,CardId.Stampede,CardId.Stomp,CardId.StoneArmor,CardId.Unrelenting,CardId.Uppercut,CardId.Vicious,CardId.Whirlwind,CardId.Aggression,CardId.Barricade,CardId.Brand,CardId.Cascade,CardId.Conflagration,CardId.CrimsonMantle,CardId.DarkEmbrace,CardId.DemonForm,CardId.Dominate,CardId.Feed,CardId.FiendFire,CardId.Hellraiser,CardId.Impervious,CardId.Juggernaut,CardId.Mangle,CardId.NotYet,CardId.Offering,CardId.OneTwoPunch,CardId.PactsEnd,CardId.PrimalForce,CardId.Pyre,CardId.Stoke,CardId.TearAsunder,CardId.Thrash,CardId.Unmovable})});
    public static CombatState CreateScenario(ulong seed=42) { var s=new CombatState(seed); s.CreateCreature(EntityType.Player,0,80); s.CreateCreature(EntityType.Enemy,0,40); for(int i=0;i<5;i++)s.CreateCard((int)CardId.Strike,PileType.Draw); for(int i=0;i<4;i++)s.CreateCard((int)CardId.Defend,PileType.Draw); s.CreateCard((int)CardId.Bash,PileType.Draw); s.ShuffleDrawPile(); return s; }
}
