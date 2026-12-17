using System.Runtime.CompilerServices;
using SpireSim2.Core;

namespace SpireSim2.Search;

// Privileged exact logical-world identity. Never use as an observation key.
// Borrowed probes refer to scratch until its next write; Freeze before retention.
internal readonly struct ExactStateKey : IEquatable<ExactStateKey>
{
    private readonly int[] values;
    private readonly int length, hash;

    internal ExactStateKey(int[] values, int length, int hash)
    { this.values = values; this.length = length; this.hash = hash; }

    internal int Length => length;
    internal ReadOnlySpan<int> Tokens => values.AsSpan(0, length);
    internal ExactStateKey Freeze() => new(Tokens.ToArray(), length, hash);
    public override int GetHashCode() => hash;
    public bool Equals(ExactStateKey other) => hash == other.hash && Tokens.SequenceEqual(other.Tokens);
    public override bool Equals(object? obj) => obj is ExactStateKey other && Equals(other);
}

// Strict logical identity within a single immutable GameData/simulator. Includes
// typed allocation cursors, all live IDs and DataIndex, raw attribute and pile
// ordering, subscriptions, continuation, outcome and the three full PCG states.
// Backing capacities, unused tails and unreachable dead typed values are omitted.
// No normalization, no persistent/wire format, no search RNG or search depth.
internal sealed class ExactStateKeyBuffer
{
    private static readonly PileType[] PileTypes = Enum.GetValues<PileType>();
    private static readonly EntityType[] EntityTypes = Enum.GetValues<EntityType>();
    private int[] values = new int[256];
    private int count;

    internal ExactStateKey CreateProbe(CombatState s)
    {
        count = 0;
        Add(s.Turn); Add(s.IsPlayerTurn ? 1 : 0); Add((int)s.Outcome);
        Add(s.PlayerId); Add(s.EntityCount);
        Add(s.CreatureSlotCount); Add(s.CardSlotCount);
        foreach (var type in EntityTypes)
            if (type is EntityType.Relic or EntityType.Potion or EntityType.Buff or EntityType.Enhancement or EntityType.Modifier)
                Add(s.OwnedSlotCount(type));
        var p = s.Player;
        Add(p.Energy); Add(p.Stars); Add(p.Dexterity); Add(p.AttacksPlayedThisTurn);
        Add(p.CardsExhaustedThisTurn); Add(p.CardsExhaustedThisCombat);
        Add(p.HpLossEventsThisTurn); Add(p.HpLossEventsThisCombat);
        Rng(s.DeckRng); Rng(s.EnemyRng); Rng(s.EffectRng);
        Sequence(s.EnemyIds);
        for (int id = 0; id < s.EntityCount; id++)
        {
            if (!s.IsAlive(id)) { Add((int)EntityType.None); continue; }
            var e = s.GetEntity(id);
            Add((int)e.Type); Add(e.DataIndex); Add(e.DefinitionId); Add(e.OwnerId);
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
            var attrs = s.Attributes(id).Entries;
            Add(attrs.Length);
            foreach (var attr in attrs) { Add((int)attr.Type); Add(attr.Value); }
        }
        foreach (var pile in PileTypes) Sequence(s.Pile(pile));
        for (int i = 0; i < (int)EventType.Count; i++) Sequence(s.Subscribers((EventType)i));
        var d = s.PendingDecision;
        Add((int)d.Type); Add(d.SourceEntityId); Add((int)d.SourcePile); Add((int)d.DestinationPile);
        Add(d.Remaining); Add(d.Optional ? 1 : 0); Add(d.Upgrade ? 1 : 0);
        Add(s.EffectCount);
        foreach (var e in s.Effects)
        {
            Add((int)e.Type); Add(e.SourceId); Add(e.TargetId); Add(e.Value); Add(e.SecondaryValue);
            Add((int)e.Event.Type); Add(e.Event.SourceId); Add(e.Event.TargetId);
            Add(e.Event.CardId); Add(e.Event.Value); Add(e.Event.IsAttack ? 1 : 0);
        }
        // Hash is only a dictionary index: equality verifies the entire payload.
        uint hash = 2166136261u;
        unchecked
        {
            for (int i = 0; i < count; i++) hash = (hash ^ (uint)values[i]) * 16777619u;
            hash ^= hash >> 16; hash *= 0x85ebca6bu;
            hash ^= hash >> 13; hash *= 0xc2b2ae35u; hash ^= hash >> 16;
        }
        return new(values, count, unchecked((int)hash));
    }

    private void Rng(Pcg32 rng)
    {
        var (state, increment) = rng.Snapshot;
        Add(unchecked((int)state)); Add(unchecked((int)(state >> 32)));
        Add(unchecked((int)increment)); Add(unchecked((int)(increment >> 32)));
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
