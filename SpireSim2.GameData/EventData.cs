using SpireSim2.Core;
namespace SpireSim2.GameData;
public enum BuffId { Thorns=1, Plating, Barricade, DemonForm, FeelNoPain, DarkEmbrace, Rupture, Juggernaut, Corruption, Juggling, Pyre, CrimsonMantle, Aggression, Vicious, Inferno, Hellraiser, Stampede, Colossus, Cruelty, FlameBarrier, Unmovable }
public enum RelicId { PenNib=1, BagOfPreparation }
public enum EnhancementId { Discount=1 }
public static class EventData
{
    public static EventDefinition[] Create()=>new EventDefinition[] {
        new(EntityType.Buff,(int)BuffId.Thorns,new EventBinding(EventType.AfterDamageApplied,Thorns),new EventBinding(EventType.CalculateFatalRetaliation,FatalThorns)),
        new(EntityType.Buff,(int)BuffId.Plating,new EventBinding(EventType.AfterDamageApplied,ReducePlating),new EventBinding(EventType.OnTurnEnd,Plating)),
        new(EntityType.Relic,(int)RelicId.PenNib,new EventBinding(EventType.CalculateDamage,PenNibDamage),new EventBinding(EventType.AfterCardPlayed,PenNibCount)),
        new(EntityType.Relic,(int)RelicId.BagOfPreparation,new EventBinding(EventType.AfterFirstDraw,Bag)),
        new(EntityType.Enhancement,(int)EnhancementId.Discount,new EventBinding(EventType.CalculateEnergyCost,Discount))
    };
    internal static void Thorns(CombatSimulator sim,CombatState s,int id,CombatEvent e) { int owner=s.GetEntity(id).OwnerId; if(e.IsAttack&&e.TargetId==owner&&e.SourceId!=owner&&s.IsAlive(e.SourceId)&&s.Owned(id).Amount>0)sim.Enqueue(s,new(EffectType.ReactiveDamage,owner,e.SourceId,s.Owned(id).Amount)); }
    internal static void FatalThorns(CombatState s,int id,ref CalculationContext e) { if(e.TargetId==s.GetEntity(id).OwnerId&&e.SourceId!=e.TargetId) e.Value=(int)Math.Min(int.MaxValue,(long)e.Value+Math.Max(0,s.Owned(id).Amount)); }
    private static void ReducePlating(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.TargetId==s.GetEntity(id).OwnerId&&e.Value>0) { if(--s.Owned(id).Amount<=0)s.DeleteEntity(id); } }
    private static void Plating(CombatSimulator sim,CombatState s,int id,CombatEvent e) { int owner=s.GetEntity(id).OwnerId; if(e.SourceId==owner)sim.Enqueue(s,new(EffectType.GainOwnerBlock,id,owner,s.Owned(id).Amount)); }
    private static void PenNibDamage(CombatState s,int id,ref CalculationContext e) { if(e.SourceId==s.GetEntity(id).OwnerId&&e.CardId>=0&&s.Owned(id).Amount==9)e.Value=(int)Math.Min(int.MaxValue,2L*e.Value); }
    private static void PenNibCount(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.SourceId==s.GetEntity(id).OwnerId&&s.IsAlive(e.CardId)&&sim.GetCardDefinition(s,e.CardId).Type==CardType.Attack)s.Owned(id).Amount=(s.Owned(id).Amount+1)%10; }
    private static void Bag(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.SourceId==s.GetEntity(id).OwnerId)sim.Enqueue(s,new(EffectType.DrawCards,id,-1,2)); }
    private static void Discount(CombatState s,int id,ref CalculationContext e) { if(e.CardId==s.GetEntity(id).OwnerId)e.Value-=s.Owned(id).Amount; }
}
