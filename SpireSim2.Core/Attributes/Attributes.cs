namespace SpireSim2.Core;

public enum AttributeType { None, AttackDamage, BlockValue, BuffToGain, Thorns, Plating, EnergyCost, TemporaryStrength, BonusDamage, HpLossPerTurn, Replay, NextAttackReplay, NoDraw, TemporaryFree, NextFreeAttack, FirstBlockUsed, FatalMaxHp, UnmovableActive }
public struct Attribute { public AttributeType Type; public int Value; }
// Owned by CombatState; never copy this struct as an independent mutable value.
public struct Attributes
{
    private Attribute[]? items;
    public int Count { get; private set; }
    // Used only for exact-world inspection; preserves insertion/swap-removal order.
    internal readonly ReadOnlySpan<Attribute> Entries => items.AsSpan(0, Count);
    private int Find(AttributeType type) { for (int i=0;i<Count;i++) if(items![i].Type==type) return i; return -1; }
    public bool Exists(AttributeType type) => Find(type)>=0;
    public int GetOrDefault(AttributeType type) => GetOrDefault(type,0);
    public int GetOrDefault(AttributeType type,int fallback) { int i=Find(type); return i<0?fallback:items![i].Value; }
    public ref int Get(AttributeType type) { int i=Find(type); if(i<0) throw new KeyNotFoundException(); return ref items![i].Value; }
    public ref int GetOrAdd(AttributeType type) {
        if(type==AttributeType.None) throw new ArgumentException(nameof(type));
        int i=Find(type); if(i>=0) return ref items![i].Value;
        if(items==null || Count==items.Length) Array.Resize(ref items, Math.Max(2,Count*2));
        i=Count++; items![i]=new Attribute { Type=type }; return ref items[i].Value;
    }
    public bool Remove(AttributeType type) { int i=Find(type); if(i<0)return false; items![i]=items[--Count]; return true; }
    internal void Clear() => Count=0;
    internal void CopyFrom(in Attributes source) {
        if(source.Count>0) { if(items==null || items.Length<source.Count) items=new Attribute[source.Count]; Array.Copy(source.items!,items,source.Count); } Count=source.Count;
    }
}
