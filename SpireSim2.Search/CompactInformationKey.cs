using System.Runtime.CompilerServices;
using SpireSim2.Core;

namespace SpireSim2.Search;

// A borrowed probe is valid only until the originating buffer is written again.
// Only Freeze() results (owned, privately held arrays) may be retained by the tree.
internal readonly struct CompactInformationKey : IEquatable<CompactInformationKey>
{
    private readonly int[] values;
    private readonly int length;
    private readonly int hash;

    internal CompactInformationKey(int[] values, int length, int hash)
    {
        this.values = values;
        this.length = length;
        this.hash = hash;
    }

    internal ReadOnlySpan<int> Tokens => values.AsSpan(0, length);
    internal int Length => length;
    internal CompactInformationKey Freeze() => new(Tokens.ToArray(), length, hash);
    public override int GetHashCode() => hash;
    public bool Equals(CompactInformationKey other) =>
        hash == other.hash && Tokens.SequenceEqual(other.Tokens);
    public override bool Equals(object? obj) => obj is CompactInformationKey other && Equals(other);
}

// Per search (or warmed benchmark) workspace. No state references retained.
// Exact same fields/order as InformationKey.Create, except lossless attribute-mask
// encoding. Keep both serializers in sync; regression tests compare token streams.
internal sealed class CompactInformationKeyBuffer
{
    private static readonly AttributeType[] AttributeTypes = Enum.GetValues<AttributeType>();
    private static readonly PileType[] PileTypes = Enum.GetValues<PileType>();
    private int[] values = new int[256];
    private int count;

    internal CompactInformationKey CreateProbe(CombatState s)
    {
        if (!InformationKey.Supports(s)) throw new ArgumentException("Unsupported information context", nameof(s));
        count = 0;
        Add(s.Turn); Add(s.PlayerId); Add(s.EntityCount);
        var p = s.Player;
        Add(p.Energy); Add(p.Stars); Add(p.Dexterity); Add(p.AttacksPlayedThisTurn);
        Add(p.CardsExhaustedThisTurn); Add(p.CardsExhaustedThisCombat); Add(p.HpLossEventsThisTurn); Add(p.HpLossEventsThisCombat);
        for (int id = 0; id < s.EntityCount; id++)
        {
            if (!s.IsAlive(id)) { Add(0); continue; }
            var e = s.GetEntity(id); Add((int)e.Type); Add(e.DefinitionId); Add(e.OwnerId);
            switch (e.Type)
            {
                case EntityType.Player: case EntityType.Enemy: case EntityType.Pet:
                    var c = s.Creature(id);
                    Add(c.MaxHp); Add(c.Hp); Add(c.Strength); Add(c.Block); Add(c.Vulnerable); Add(c.Weak);
                    break;
                case EntityType.Card:
                    var card = s.Card(id); Add((int)card.Pile); Add(card.Upgraded ? 1 : 0); break;
                default: Add(s.Owned(id).Amount); break;
            }
            AddAttributes(ref s.Attributes(id));
        }
        foreach (var pile in PileTypes)
            if (pile != PileType.Draw) Sequence(s.Pile(pile));
        for (int i = 0; i < (int)EventType.Count; i++) Sequence(s.Subscribers((EventType)i));
        var d = s.PendingDecision;
        Add((int)d.Type); Add(d.SourceEntityId); Add((int)d.SourcePile); Add((int)d.DestinationPile);
        Add(d.Remaining); Add(d.Optional ? 1 : 0); Add(d.Upgrade ? 1 : 0);
        Add(s.EffectCount);
        foreach (var e in s.Effects)
        {
            Add((int)e.Type); Add(e.SourceId); Add(e.TargetId); Add(e.Value); Add(e.SecondaryValue);
            Add((int)e.Event.Type); Add(e.Event.SourceId); Add(e.Event.TargetId); Add(e.Event.CardId); Add(e.Event.Value); Add(e.Event.IsAttack ? 1 : 0);
        }

        // Hash over the used range only. It is an index, not an identity:
        // CompactInformationKey.Equals checks the complete token sequence.
        uint hash = 2166136261u;
        unchecked
        {
            for (int i = 0; i < count; i++) hash = (hash ^ (uint)values[i]) * 16777619u;
            hash ^= hash >> 16; hash *= 0x85ebca6bu;
            hash ^= hash >> 13; hash *= 0xc2b2ae35u; hash ^= hash >> 16;
        }
        return new(values, count, unchecked((int)hash));
    }

    private void AddAttributes(ref Attributes attrs)
    {
        // One 32-bit presence mask per group of defined attributes, then values
        // in enum order. A present zero is distinct from absence. This retains
        // the reference's omission of undefined attribute types.
        for (int first = 0; first < AttributeTypes.Length; first += 32)
        {
            int maskSlot = count;
            Add(0);
            if (attrs.Count == 0) continue;
            uint mask = 0;
            int n = Math.Min(32, AttributeTypes.Length - first);
            for (int i = 0; i < n; i++)
            {
                var type = AttributeTypes[first + i];
                if (!attrs.Exists(type)) continue;
                mask |= 1u << i;
                Add(attrs.GetOrDefault(type));
            }
            // Index, not a ref: Add may have resized values.
            values[maskSlot] = unchecked((int)mask);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Add(int value)
    {
        if (count == values.Length) Grow(1);
        values[count++] = value;
    }

    private void Sequence(ReadOnlySpan<int> sequence)
    {
        Add(sequence.Length);
        if (sequence.Length > values.Length - count) Grow(sequence.Length);
        sequence.CopyTo(values.AsSpan(count));
        count += sequence.Length;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow(int extra) =>
        Array.Resize(ref values, Math.Max(checked(count + extra), checked(values.Length * 2)));
}
