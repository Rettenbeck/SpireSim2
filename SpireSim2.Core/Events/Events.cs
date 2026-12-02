namespace SpireSim2.Core;

public enum EventType : byte { CalculateVulnerableBonus, CalculateDamage, CalculateBlock, CalculateEnergyCost, CalculateBlockReset, CalculateCardExhaust, CalculateFatalRetaliation, AfterDamageApplied, AfterCardPlayed, OnTurnStart, OnTurnEnd, AfterFirstDraw, AfterCardExhausted, AfterHpLost, AfterBlockGained, AfterVulnerableApplied, AfterCardDrawn, Count }
public struct CalculationContext { public int SourceId, TargetId, CardId, Value; public CardType CardType; public bool ConsumeBlockCharge; }
public readonly record struct CombatEvent(EventType Type,int SourceId,int TargetId,int CardId,int Value,bool IsAttack=false);
public delegate void CalculationHandler(CombatState state,int listener,ref CalculationContext context);
public delegate void ReactionHandler(CombatSimulator simulator,CombatState state,int listener,CombatEvent context);
public sealed class EventBinding
{
    public EventType Type {get;}
    internal CalculationHandler? Calculation {get;}
    internal ReactionHandler? Reaction {get;}
    public EventBinding(EventType type,CalculationHandler handler) { if((uint)type>=(uint)EventType.AfterDamageApplied)throw new ArgumentException(nameof(type)); Type=type; Calculation=handler??throw new ArgumentNullException(nameof(handler)); }
    public EventBinding(EventType type,ReactionHandler handler) { if((int)type<(int)EventType.AfterDamageApplied||(int)type>=(int)EventType.Count)throw new ArgumentException(nameof(type)); Type=type; Reaction=handler??throw new ArgumentNullException(nameof(handler)); }
}
public sealed class EventDefinition
{
    public EntityType EntityType {get;}
    public int DefinitionId {get;}
    private readonly EventBinding[] bindings;
    public ReadOnlySpan<EventBinding> Bindings=>bindings;
    public EventDefinition(EntityType type,int id,params EventBinding[] bindings) { EntityType=type; DefinitionId=id; this.bindings=(EventBinding[])bindings.Clone(); var seen=new HashSet<EventType>(); foreach(var b in bindings)if(!seen.Add(b.Type))throw new ArgumentException("Duplicate event binding"); }
    internal EventBinding? Find(EventType type) { foreach(var b in bindings)if(b.Type==type)return b; return null; }
}
internal sealed class SubscriptionRegistry
{
    private int[] ids=Array.Empty<int>();
    private readonly int[] offsets=new int[(int)EventType.Count+1];
    internal ReadOnlySpan<int> Get(EventType type) { int t=(int)type; return ids.AsSpan(offsets[t],offsets[t+1]-offsets[t]); }
    internal void Add(EventType type,int id) { int t=(int)type; if(Get(type).Contains(id))return; int count=offsets[^1],pos=offsets[t+1]; if(ids.Length==count)Array.Resize(ref ids,Math.Max(4,count*2)); Array.Copy(ids,pos,ids,pos+1,count-pos); ids[pos]=id; for(int i=t+1;i<offsets.Length;i++)offsets[i]++; }
    internal void Remove(int id) { for(int t=0;t<(int)EventType.Count;t++) { int index=Get((EventType)t).IndexOf(id); if(index<0)continue; int pos=offsets[t]+index; Array.Copy(ids,pos+1,ids,pos,offsets[^1]-pos-1); for(int i=t+1;i<offsets.Length;i++)offsets[i]--; } }
    internal void CopyFrom(SubscriptionRegistry source) { int n=source.offsets[^1]; if(ids.Length<n)Array.Resize(ref ids,n); Array.Copy(source.ids,ids,n); Array.Copy(source.offsets,offsets,offsets.Length); }
}
