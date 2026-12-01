using SpireSim2.Core;
namespace SpireSim2.GameData;
public static class IroncladPowerData
{
    public static IEnumerable<BuffDefinition> Buffs() {
        foreach(var id in Enum.GetValues<BuffId>())yield return new((int)id,id is BuffId.Barricade or BuffId.Corruption or BuffId.Hellraiser?BuffStackingMode.Unique:BuffStackingMode.Additive);
    }
    public static IEnumerable<(CardDefinition Normal,CardDefinition Upgraded)> Cards() {
        yield return Power(CardId.Barricade,BuffId.Barricade,3,2,1,1);
        yield return Power(CardId.DemonForm,BuffId.DemonForm,3,3,3,4);
        yield return Power(CardId.FeelNoPain,BuffId.FeelNoPain,1,1,3,4);
        yield return Power(CardId.DarkEmbrace,BuffId.DarkEmbrace,2,1,1,1);
        yield return Power(CardId.Rupture,BuffId.Rupture,1,1,1,2);
        yield return Power(CardId.Juggernaut,BuffId.Juggernaut,2,2,6,8);
    }
    private static (CardDefinition,CardDefinition) Power(CardId card,BuffId buff,int cost,int upgradedCost,int amount,int upgradedAmount)=>new CardDefinitionBuilder(card).Type(CardType.Power).Cost(cost,upgradedCost).ApplyBuff((int)buff,amount,upgradedAmount).Build();
    public static EventDefinition[] Events()=>new EventDefinition[] {
        new(EntityType.Buff,(int)BuffId.Barricade,new EventBinding(EventType.CalculateBlockReset,KeepBlock)),
        new(EntityType.Buff,(int)BuffId.DemonForm,new EventBinding(EventType.OnTurnStart,Demon)),
        new(EntityType.Buff,(int)BuffId.FeelNoPain,new EventBinding(EventType.AfterCardExhausted,Feel)),
        new(EntityType.Buff,(int)BuffId.DarkEmbrace,new EventBinding(EventType.AfterCardExhausted,Embrace)),
        new(EntityType.Buff,(int)BuffId.Rupture,new EventBinding(EventType.AfterHpLost,Rupture)),
        new(EntityType.Buff,(int)BuffId.Juggernaut,new EventBinding(EventType.AfterBlockGained,Juggernaut))
    };
    private static int Owner(CombatState s,int id)=>s.GetEntity(id).OwnerId;
    private static void KeepBlock(CombatState s,int id,ref CalculationContext e) { if(e.TargetId==Owner(s,id))e.Value=0; }
    private static void Demon(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.SourceId==Owner(s,id)&&e.SourceId==s.PlayerId)sim.Enqueue(s,new(EffectType.GainStrength,id,-1,s.Owned(id).Amount)); }
    private static void Feel(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.SourceId==Owner(s,id))sim.Enqueue(s,new(EffectType.GainOwnerBlock,id,e.SourceId,s.Owned(id).Amount)); }
    private static void Embrace(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.SourceId==Owner(s,id))sim.Enqueue(s,new(EffectType.DrawCards,id,-1,s.Owned(id).Amount)); }
    private static void Rupture(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(s.IsPlayerTurn&&e.TargetId==Owner(s,id)&&e.Value>0)sim.Enqueue(s,new(EffectType.GainStrength,id,-1,s.Owned(id).Amount)); }
    private static void Juggernaut(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.TargetId==Owner(s,id)&&e.Value>0)sim.Enqueue(s,new(EffectType.RandomPowerDamage,id,-1,s.Owned(id).Amount)); }
}
