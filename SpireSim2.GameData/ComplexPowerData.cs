using SpireSim2.Core;
namespace SpireSim2.GameData;
public static class ComplexPowerData
{
    private static CardDefinitionBuilder Power(CardId card,int cost,int? up=null)=>new CardDefinitionBuilder(card).Type(CardType.Power).Cost(cost,up);
    public static IEnumerable<(CardDefinition Normal,CardDefinition Upgraded)> Cards() {
        yield return Power(CardId.Corruption,3,2).ApplyBuff((int)BuffId.Corruption,1).Build();
        yield return Power(CardId.Juggling,1).Innate(false,true).ApplyBuff((int)BuffId.Juggling,1).Build();
        yield return Power(CardId.Inflame,1).GainStrength(2,3).Build();
        yield return Power(CardId.StoneArmor,1).ApplyBuff((int)BuffId.Plating,4,6).Build();
        yield return Power(CardId.Pyre,2).ApplyBuff((int)BuffId.Pyre,1,2).Build();
        yield return Power(CardId.CrimsonMantle,1).Specialized(300,7,10).Build();
        yield return Power(CardId.Aggression,1).Innate(false,true).ApplyBuff((int)BuffId.Aggression,1).Build();
        yield return Power(CardId.Vicious,1).ApplyBuff((int)BuffId.Vicious,1,2).Build();
        yield return Power(CardId.Inferno,1).Specialized(301,6,9).Build();
    }
    public static EventDefinition[] Events()=>new EventDefinition[] {
        new(EntityType.Buff,(int)BuffId.Corruption,new EventBinding(EventType.CalculateEnergyCost,FreeSkill),new EventBinding(EventType.CalculateCardExhaust,ExhaustSkill)),
        new(EntityType.Buff,(int)BuffId.Juggling,new EventBinding(EventType.AfterCardPlayed,Juggle)),
        new(EntityType.Buff,(int)BuffId.Pyre,new EventBinding(EventType.OnTurnStart,Pyre)),
        new(EntityType.Buff,(int)BuffId.CrimsonMantle,new EventBinding(EventType.OnTurnStart,Mantle)),
        new(EntityType.Buff,(int)BuffId.Aggression,new EventBinding(EventType.OnTurnStart,Aggression)),
        new(EntityType.Buff,(int)BuffId.Vicious,new EventBinding(EventType.AfterVulnerableApplied,Vicious)),
        new(EntityType.Buff,(int)BuffId.Inferno,new EventBinding(EventType.OnTurnStart,InfernoStart),new EventBinding(EventType.AfterHpLost,InfernoDamage))
    };
    private static int Owner(CombatState s,int id)=>s.GetEntity(id).OwnerId;
    private static bool OwnTurn(CombatState s,int id,CombatEvent e)=>e.SourceId==s.PlayerId&&e.SourceId==Owner(s,id);
    private static void FreeSkill(CombatState s,int id,ref CalculationContext e) { if(e.SourceId==Owner(s,id)&&e.CardType==CardType.Skill)e.Value=0; }
    private static void ExhaustSkill(CombatState s,int id,ref CalculationContext e) { if(e.SourceId==Owner(s,id)&&e.CardType==CardType.Skill)e.Value=1; }
    private static void Juggle(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(OwnTurn(s,id,e)&&e.Value==3&&s.IsAlive(e.CardId)&&sim.GetCardDefinition(s,e.CardId).Type==CardType.Attack)for(int i=0;i<s.Owned(id).Amount;i++)sim.Enqueue(s,new(EffectType.CopyCard,e.CardId,-1,(int)PileType.Hand)); }
    private static void Pyre(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(OwnTurn(s,id,e))sim.Enqueue(s,new(EffectType.GainEnergy,id,-1,s.Owned(id).Amount)); }
    private static void Mantle(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(!OwnTurn(s,id,e))return; sim.Enqueue(s,new(EffectType.GainOwnerBlock,id,e.SourceId,s.Owned(id).Amount)); sim.Enqueue(s,new(EffectType.LoseHp,id,-1,Math.Max(1,s.Attributes(id).GetOrDefault(AttributeType.HpLossPerTurn)))); }
    private static void Aggression(CombatSimulator sim,CombatState s,int id,CombatEvent e) {
        if(!OwnTurn(s,id,e))return;
        for(int n=0;n<s.Owned(id).Amount&&s.Pile(PileType.Hand).Length<10;n++) {
            int count=0; foreach(int card in s.Pile(PileType.Discard))if(sim.GetCardDefinition(s,card).Type==CardType.Attack)count++;
            if(count==0)return; int pick=s.EffectRng.NextInt(count),chosen=-1;
            foreach(int card in s.Pile(PileType.Discard))if(sim.GetCardDefinition(s,card).Type==CardType.Attack&&pick--==0) { chosen=card; break; }
            s.SetUpgraded(chosen,true); s.MoveCard(chosen,PileType.Hand);
        }
    }
    private static void Vicious(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(OwnTurn(s,id,e)&&e.Value>0)sim.Enqueue(s,new(EffectType.DrawCards,id,-1,s.Owned(id).Amount)); }
    private static void InfernoStart(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(OwnTurn(s,id,e))sim.Enqueue(s,new(EffectType.LoseHp,id,-1,Math.Max(1,s.Attributes(id).GetOrDefault(AttributeType.HpLossPerTurn)))); }
    private static void InfernoDamage(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(!s.IsPlayerTurn||e.TargetId!=Owner(s,id)||e.Value<=0)return; for(int i=s.EntityCount-1;i>=0;i--)if(s.IsAlive(i)&&s.GetEntity(i).Type==EntityType.Enemy)sim.Enqueue(s,new(EffectType.ReactiveDamage,Owner(s,id),i,s.Owned(id).Amount)); }
}
