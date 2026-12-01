using SpireSim2.Core;
namespace SpireSim2.GameData;
internal static class IroncladManipulationData {
 internal static (CardDefinition Normal,CardDefinition Upgraded)[] Create()=>new[] {
 new CardDefinitionBuilder(CardId.Anger).Type(CardType.Attack).Cost(0).DealDamage(6,8).Specialized(200).Build(),
 new CardDefinitionBuilder(CardId.Armaments).Type(CardType.Skill).Cost(1).GainBlock(5).Specialized(201,0,1).Build(),
 new CardDefinitionBuilder(CardId.BurningPact).Type(CardType.Skill).Cost(1).MoveSelectedCards(PileType.Hand,PileType.Exhaust).DrawCards(2,3).Build(),
 new CardDefinitionBuilder(CardId.Cinder).Type(CardType.Attack).Cost(2).DealDamage(18,24).Specialized(202).Build(),
 new CardDefinitionBuilder(CardId.TrueGrit).Type(CardType.Skill).Cost(1).GainBlock(7,9).Specialized(202,0,1).Build(),
 new CardDefinitionBuilder(CardId.SecondWind).Type(CardType.Skill).Cost(1).Specialized(203,5,7).Build(),
 new CardDefinitionBuilder(CardId.FiendFire).Type(CardType.Attack).Cost(2).Target(TargetingType.Enemy).Specialized(205,7,10).Exhaust().Build(),
 new CardDefinitionBuilder(CardId.Rampage).Type(CardType.Attack).Cost(1).DealDamage(10).Specialized(204,5,10).Build(),
 new CardDefinitionBuilder(CardId.Thrash).Type(CardType.Attack).Cost(1).MultiHit(4,2,6,2).Specialized(207).Build(),
 new CardDefinitionBuilder(CardId.PactsEnd).Type(CardType.Attack).Cost(0).Target(TargetingType.AllEnemies).Specialized(206,18,24).Build(),
 new CardDefinitionBuilder(CardId.PrimalForce).Type(CardType.Skill).Cost(0).Specialized(208,0,1).Build(),
 new CardDefinitionBuilder(CardId.GiantRock).Type(CardType.Attack).Cost(1).DealDamage(20,24).Build()
 };
 internal static IEnumerable<KeyValuePair<int,SpecializedHandler>> Handlers() { for(int i=200;i<=208;i++)yield return new(i,Resolve); }
 private static void Resolve(CombatSimulator sim,CombatState s,EffectInstance e) {
 switch(e.SecondaryValue) {
 case 200: sim.CopyCard(s,e.SourceId,PileType.Discard); break;
 case 201: sim.Enqueue(s,e with {Type=e.Value==0?EffectType.SelectUpgrade:EffectType.UpgradeHand}); break;
 case 202: if(e.Value!=0)sim.Enqueue(s,new(EffectType.MoveSelectedCards,e.SourceId,-1,1,(int)PileType.Hand|((int)PileType.Exhaust<<8))); else if(s.Pile(PileType.Hand).Length>0)sim.ExhaustCard(s,s.Pile(PileType.Hand)[s.EffectRng.NextInt(s.Pile(PileType.Hand).Length)]); break;
 case 203: sim.Enqueue(s,e with {Type=EffectType.ExhaustBatch,SecondaryValue=1}); break;
 case 204: sim.Enqueue(s,e with {Type=EffectType.ModifyDamage}); break;
 case 205: sim.Enqueue(s,e with {Type=EffectType.ExhaustBatch,SecondaryValue=0}); break;
 case 206: if(s.Pile(PileType.Exhaust).Length>=3)sim.Enqueue(s,e with {Type=EffectType.DealDamage}); break;
 case 207: int count=0; foreach(int id in s.Pile(PileType.Hand))if(sim.GetCardDefinition(s,id).Type==CardType.Attack)count++; if(count==0)break; int pick=s.EffectRng.NextInt(count); foreach(int id in s.Pile(PileType.Hand))if(sim.GetCardDefinition(s,id).Type==CardType.Attack&&pick--==0) { int damage=sim.PreviewAttackDamage(s,id); sim.Enqueue(s,new(EffectType.ModifyDamage,e.SourceId,-1,damage)); sim.ExhaustCard(s,id); break; } break;
 case 208: foreach(int id in s.Pile(PileType.Hand))if(sim.GetCardDefinition(s,id).Type==CardType.Attack)sim.TransformCard(s,id,CardId.GiantRock,e.Value!=0); break;
 }
 }
}
