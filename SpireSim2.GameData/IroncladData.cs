using SpireSim2.Core;
namespace SpireSim2.GameData;
internal static class IroncladData
{
    internal static (CardDefinition Normal,CardDefinition Upgraded)[] Create()=>new[] {
        new CardDefinitionBuilder(CardId.BloodWall).Type(CardType.Skill).Cost(2).LoseHp(2).GainBlock(16,20).Build(),
        new CardDefinitionBuilder(CardId.Breakthrough).Type(CardType.Attack).Cost(1).Target(TargetingType.AllEnemies).LoseHp(1).DealDamage(9,13).Build(),
        new CardDefinitionBuilder(CardId.Headbutt).Type(CardType.Attack).Cost(1).DealDamage(9,12).MoveSelectedCards(PileType.Discard,PileType.Draw).Build(),
        new CardDefinitionBuilder(CardId.IronWave).Type(CardType.Attack).Cost(1).GainBlock(5,7).DealDamage(5,7).Build(),
        new CardDefinitionBuilder(CardId.MoltenFist).Type(CardType.Attack).Cost(1).DealDamage(10,14).DoubleVulnerable().Exhaust().Build(),
        new CardDefinitionBuilder(CardId.PommelStrike).Type(CardType.Attack).Cost(1).DealDamage(9,10).DrawCards(1,2).Build(),
        new CardDefinitionBuilder(CardId.ShrugItOff).Type(CardType.Skill).Cost(1).GainBlock(8,11).DrawCards(1).Build(),
        new CardDefinitionBuilder(CardId.SwordBoomerang).Type(CardType.Attack).Cost(1).MultiHit(3,3,3,4,TargetingType.RandomEnemy).Build(),
        new CardDefinitionBuilder(CardId.Taunt).Type(CardType.Skill).Cost(1).GainBlock(6,7).ApplyVulnerable(1,2).Build(),
        new CardDefinitionBuilder(CardId.Tremble).Type(CardType.Skill).Cost(1).ApplyVulnerable(3,4).Exhaust().Build(),
        new CardDefinitionBuilder(CardId.TwinStrike).Type(CardType.Attack).Cost(1).MultiHit(5,2,7,2).Build(),
        new CardDefinitionBuilder(CardId.Bludgeon).Type(CardType.Attack).Cost(3).DealDamage(32,42).Build(),
        new CardDefinitionBuilder(CardId.Hemokinesis).Type(CardType.Attack).Cost(1).LoseHp(2).DealDamage(15,20).Build(),
        new CardDefinitionBuilder(CardId.Uppercut).Type(CardType.Attack).Cost(2).DealDamage(13).ApplyWeak(1,2).ApplyVulnerable(1,2).Build(),
        new CardDefinitionBuilder(CardId.Whirlwind).Type(CardType.Attack).Cost(0).XCost().MultiHitX(5,8,TargetingType.AllEnemies).Build(),
        new CardDefinitionBuilder(CardId.Conflagration).Type(CardType.Attack).Cost(1).MultiHit(2,4,2,5,TargetingType.AllEnemies).Build(),
        new CardDefinitionBuilder(CardId.Impervious).Type(CardType.Skill).Cost(2).GainBlock(30,40).Exhaust().Build(),
        new CardDefinitionBuilder(CardId.NotYet).Type(CardType.Skill).Cost(2).Heal(10,13).Exhaust().Build(),
        new CardDefinitionBuilder(CardId.Offering).Type(CardType.Skill).Cost(0).LoseHp(6).GainEnergy(2).DrawCards(3,5).Exhaust().Build(),
        new CardDefinitionBuilder(CardId.Break).Type(CardType.Attack).Cost(1).DealDamage(20,30).ApplyVulnerable(5,7).Build(),
    };
}
