using SpireSim2.Core;
namespace SpireSim2.GameData;
internal static class IroncladDynamicData {
    internal static (CardDefinition Normal,CardDefinition Upgraded)[] Create()=>new[] {
        new CardDefinitionBuilder(CardId.BodySlam).Type(CardType.Attack).Cost(1,0).Target(TargetingType.Enemy).Specialized(100,0,0).Build(),
        new CardDefinitionBuilder(CardId.PerfectedStrike).Type(CardType.Attack).Cost(2).Target(TargetingType.Enemy).Specialized(101,2,3).Build(),
        new CardDefinitionBuilder(CardId.AshenStrike).Type(CardType.Attack).Cost(1).Target(TargetingType.Enemy).Specialized(102,3,4).Build(),
        new CardDefinitionBuilder(CardId.Bully).Type(CardType.Attack).Cost(0).Target(TargetingType.Enemy).Specialized(103,2,3).Build(),
        new CardDefinitionBuilder(CardId.SetupStrike).Type(CardType.Attack).Cost(1).Target(TargetingType.Enemy).DealDamage(7,9).Specialized(104,3,4).Build(),
        new CardDefinitionBuilder(CardId.Mangle).Type(CardType.Attack).Cost(3).Target(TargetingType.Enemy).DealDamage(20,26).Specialized(105,10,15).Build(),
        new CardDefinitionBuilder(CardId.Dismantle).Type(CardType.Attack).Cost(1).Target(TargetingType.Enemy).Specialized(106,8,10).Build(),
        new CardDefinitionBuilder(CardId.EvilEye).Type(CardType.Skill).Cost(1).Target(TargetingType.None).Specialized(107,8,11).Build(),
        new CardDefinitionBuilder(CardId.ExpectAFight).Type(CardType.Skill).Cost(3).Target(TargetingType.None).Specialized(108,5,8).Build(),
        new CardDefinitionBuilder(CardId.Rage).Type(CardType.Skill).Cost(0).Target(TargetingType.None).Specialized(109,3,5).Build(),
        new CardDefinitionBuilder(CardId.Spite).Type(CardType.Attack).Cost(0).Target(TargetingType.Enemy).Specialized(110,2,3).Build(),
        new CardDefinitionBuilder(CardId.Stomp).Type(CardType.Attack).Cost(3).Target(TargetingType.AllEnemies).DealDamage(12,15).Build(),
        new CardDefinitionBuilder(CardId.TearAsunder).Type(CardType.Attack).Cost(2).Target(TargetingType.Enemy).Specialized(112,5,7).Build(),
        new CardDefinitionBuilder(CardId.ForgottenRitual).Type(CardType.Skill).Cost(1).Target(TargetingType.None).GainEnergy(3,4).Exhaust().Build(),
    };
    internal static IEnumerable<KeyValuePair<int,SpecializedHandler>> Handlers() {
        for(int i=100;i<=112;i++)yield return new(i,Resolve);
    }
    private static void Resolve(CombatSimulator sim,CombatState s,EffectInstance e) {
        int p=s.PlayerId, v=e.Value, target=e.TargetId;
        void Push(EffectType type,int value,int secondary=0,int? to=null)=>sim.Enqueue(s,new(type,e.SourceId,to??target,value,secondary));
        switch(e.SecondaryValue) {
            case 100: Push(EffectType.DealDamage,s.Creature(p).Block); break;
            case 101:
                int count=0;
                for(int i=0;i<s.EntityCount;i++)if(s.IsAlive(i)&&s.GetEntity(i).Type==EntityType.Card&&s.Card(i).Pile!=PileType.None&&(sim.GetCardDefinition(s,i).Tags&CardTag.Strike)!=0)count++;
                Push(EffectType.DealDamage,6+v*count); break;
            case 102: Push(EffectType.DealDamage,6+v*s.Pile(PileType.Exhaust).Length); break;
            case 103: if(s.IsAlive(target))Push(EffectType.DealDamage,4+v*s.Creature(target).Vulnerable); break;
            case 104: Push(EffectType.TemporaryStrength,v,to:p); break;
            case 105: Push(EffectType.TemporaryStrength,-v); break;
            case 106: if(s.IsAlive(target))Push(EffectType.DamageRepeat,v,s.Creature(target).Vulnerable>0?2:1); break;
            case 107: if(s.Player.CardsExhaustedThisTurn>0)Push(EffectType.GainBlock,v); Push(EffectType.GainBlock,v); break;
            case 108: Push(EffectType.GainBlock,(s.Card(e.SourceId).Upgraded?16:15)+v*s.Creature(p).Strength); break;
            case 109: Push(EffectType.GainBlock,v*s.Player.AttacksPlayedThisTurn); break;
            case 110: Push(EffectType.DamageRepeat,5,s.Player.HpLossEventsThisTurn>0?v:1); break;
            case 112: Push(EffectType.DamageRepeat,v,1+s.Player.HpLossEventsThisCombat); break;
        }
    }
}
