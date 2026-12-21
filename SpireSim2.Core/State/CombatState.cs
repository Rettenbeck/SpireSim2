namespace SpireSim2.Core;

public sealed partial class CombatState
{
    public const int InvalidEntityId=-1;
    private readonly Buffer<Entity> entities=new();
    private readonly Buffer<CreatureState> creatures=new();
    private readonly Buffer<int> enemyIds=new();
    // Ordered by creation ID; includes existing enemies even if HP was externally set to zero.
    public ReadOnlySpan<int> EnemyIds=>enemyIds.Span;
    private readonly Buffer<CardState> cards=new();
    private readonly Buffer<OwnedState>[] owned=Enumerable.Range(0,10).Select(_=>new Buffer<OwnedState>()).ToArray();
    private readonly Buffer<int>[] piles=Enumerable.Range(0,6).Select(_=>new Buffer<int>()).ToArray();
    private Attributes[] attributes=Array.Empty<Attributes>();
    public int EntityCount=>entities.Count;
    // These logical counts determine the next allocated typed slot, including
    // historical slots of deleted entities. Capacity and unreachable contents
    // are not part of the future logical state.
    internal int CreatureSlotCount=>creatures.Count;
    internal int CardSlotCount=>cards.Count;
    internal int OwnedSlotCount(EntityType type)=>owned[(int)type].Count;
    public int PlayerId { get; private set; }=InvalidEntityId;
    public PlayerState Player;
    public int Turn;
    public bool IsPlayerTurn {get; internal set;}
    private readonly Buffer<EffectInstance> effects=new();
    private readonly SubscriptionRegistry subscriptions=new();
    public ReadOnlySpan<int> Subscribers(EventType type)=>subscriptions.Get(type);
    internal void Subscribe(EventType type,int id)=>subscriptions.Add(type,id);
    public CombatOutcome Outcome { get; internal set; }
    public PendingDecision PendingDecision { get; internal set; }
    public int EffectCount=>effects.Count;
    public ReadOnlySpan<EffectInstance> Effects=>effects.Span;
    internal void PushEffect(EffectInstance effect)=>effects.Add(effect);
    internal EffectInstance PopEffect()=>effects.Items[--effects.Count];
    internal void ReverseEffects(int start,int count)=>Array.Reverse(effects.Items,start,count);
    internal void SetReservedExhaust(int id,int exhaust) { for(int i=effects.Count-1;i>=0;i--)if(effects.Items[i].Type==EffectType.FinalizeReservedCard&&effects.Items[i].SourceId==id) { effects.Items[i]=effects.Items[i] with {Value=exhaust}; return; } throw new InvalidOperationException("Missing reserved finalizer"); }
    internal void ClearEffects()=>effects.Count=0;
    public Pcg32 DeckRng, EnemyRng, EffectRng;
    public CombatState(ulong seed=0) { DeckRng=new(seed,1); EnemyRng=new(seed,2); EffectRng=new(seed,3); }
    private int Add(EntityType type,int index,int definition,int owner) {
        int id=entities.Count; if(attributes.Length<=id) Array.Resize(ref attributes,Math.Max(4,id*2)); attributes[id].Clear();
        return entities.Add(new Entity { Type=type,DataIndex=index,DefinitionId=definition,OwnerId=owner });
    }
    public bool IsAlive(int id)=> (uint)id<(uint)entities.Count && entities.Items[id].Type!=EntityType.None;
    public Entity GetEntity(int id) { if(!IsAlive(id)) throw new ArgumentOutOfRangeException(nameof(id)); return entities.Items[id]; }
    public int CreateCreature(EntityType type,int definition,int hp) {
        if(type is not (EntityType.Player or EntityType.Enemy or EntityType.Pet)) throw new ArgumentException(nameof(type));
        if(hp<=0 || (type==EntityType.Player && PlayerId!=InvalidEntityId)) throw new ArgumentException("Invalid creature");
        int id=Add(type,creatures.Add(new CreatureState{Hp=hp,MaxHp=hp}),definition,InvalidEntityId); if(type==EntityType.Player) { PlayerId=id; Player=default; } else if(type==EntityType.Enemy)enemyIds.Add(id); return id;
    }
    public int CreateCard(int definition,PileType pile=PileType.None,bool upgraded=false) {
        ValidatePile(pile); int id=Add(EntityType.Card,cards.Add(new CardState{Upgraded=upgraded}),definition,InvalidEntityId); MoveCard(id,pile); return id;
    }
    public int CreateOwned(EntityType type,int definition,int owner,int amount=0) {
        if(type is not (EntityType.Relic or EntityType.Potion or EntityType.Buff or EntityType.Enhancement or EntityType.Modifier)) throw new ArgumentException(nameof(type));
        GetEntity(owner); return Add(type,owned[(int)type].Add(new OwnedState{Amount=amount}),definition,owner);
    }
    public ref CreatureState Creature(int id) { var e=GetEntity(id); if(e.Type is not (EntityType.Player or EntityType.Enemy or EntityType.Pet)) throw new ArgumentException(nameof(id)); return ref creatures.Items[e.DataIndex]; }
    public CardState Card(int id) { var e=GetEntity(id); if(e.Type!=EntityType.Card) throw new ArgumentException(nameof(id)); return cards.Items[e.DataIndex]; }
    internal void ChangeCardDefinition(int id,int definition,bool upgraded) { var e=GetEntity(id); if(e.Type!=EntityType.Card)throw new ArgumentException(nameof(id)); subscriptions.Remove(id); entities.Items[id].DefinitionId=definition; cards.Items[e.DataIndex].Upgraded=upgraded; attributes[id].Clear(); }
    public void SetUpgraded(int id,bool value) { var e=GetEntity(id); if(e.Type!=EntityType.Card) throw new ArgumentException(nameof(id)); cards.Items[e.DataIndex].Upgraded=value; }
    public ref OwnedState Owned(int id) { var e=GetEntity(id); if(e.Type is not (EntityType.Relic or EntityType.Potion or EntityType.Buff or EntityType.Enhancement or EntityType.Modifier)) throw new ArgumentException(nameof(id)); return ref owned[(int)e.Type].Items[e.DataIndex]; }
    public ref Attributes Attributes(int id) { GetEntity(id); return ref attributes[id]; }
    private static void ValidatePile(PileType pile) { if((uint)pile>=6) throw new ArgumentOutOfRangeException(nameof(pile)); }
    public ReadOnlySpan<int> Pile(PileType pile) { ValidatePile(pile); return piles[(int)pile].Span; }
    public void MoveCard(int id,PileType destination) {
        ValidatePile(destination); var e=GetEntity(id); if(e.Type!=EntityType.Card) throw new ArgumentException(nameof(id)); ref var c=ref cards.Items[e.DataIndex];
        if(c.Pile==destination)return;
        if(c.Pile!=PileType.None) { var p=piles[(int)c.Pile]; int i=p.Span.IndexOf(id); if(i<0)throw new InvalidOperationException("Pile invariant"); p.RemoveAt(i); }
        if(destination==PileType.Exhaust && Turn>0) { Player.CardsExhaustedThisTurn++; Player.CardsExhaustedThisCombat++; }
        if(destination!=PileType.None)piles[(int)destination].Add(id); c.Pile=destination;
    }
    public int DrawTop() { var p=piles[(int)PileType.Draw]; if(p.Count==0)return InvalidEntityId; int id=p.Items[p.Count-1]; MoveCard(id,PileType.Hand); return id; }
    public void ShuffleDrawPile() { var p=piles[(int)PileType.Draw]; for(int i=p.Count-1;i>0;i--) { int j=DeckRng.NextInt(i+1); (p.Items[i],p.Items[j])=(p.Items[j],p.Items[i]); } }
    public void DeleteEntity(int id) {
        var e=GetEntity(id); for(int i=0;i<entities.Count;i++) if(IsAlive(i)&&entities.Items[i].OwnerId==id) DeleteEntity(i);
        if(e.Type==EntityType.Card)MoveCard(id,PileType.None);
        if(e.Type==EntityType.Enemy)enemyIds.RemoveAt(enemyIds.Span.IndexOf(id));
        if(id==PlayerId) { PlayerId=InvalidEntityId; Player=default; }
        subscriptions.Remove(id); entities.Items[id]=default; attributes[id].Clear();
    }
    public CombatState Clone() { var result=new CombatState(); result.CopyFrom(this); return result; }
    public void CopyFrom(CombatState source) {
        ArgumentNullException.ThrowIfNull(source); if(ReferenceEquals(this,source))return;
        entities.CopyFrom(source.entities); creatures.CopyFrom(source.creatures); enemyIds.CopyFrom(source.enemyIds); cards.CopyFrom(source.cards);
        for(int i=0;i<owned.Length;i++)owned[i].CopyFrom(source.owned[i]);
        for(int i=0;i<piles.Length;i++)piles[i].CopyFrom(source.piles[i]);
        if(attributes.Length<source.EntityCount)Array.Resize(ref attributes,source.EntityCount);
        for(int i=0;i<source.EntityCount;i++)attributes[i].CopyFrom(in source.attributes[i]);
        subscriptions.CopyFrom(source.subscriptions); effects.CopyFrom(source.effects); PendingDecision=source.PendingDecision; Outcome=source.Outcome; PlayerId=source.PlayerId; Player=source.Player; Turn=source.Turn; IsPlayerTurn=source.IsPlayerTurn; DeckRng=source.DeckRng; EnemyRng=source.EnemyRng; EffectRng=source.EffectRng;
    }
}
