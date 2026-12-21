namespace SpireSim2.Core;

public sealed partial class CombatState
{
    // Serialization is a detached, deliberately allocating cold path. No new
    // state, callbacks, counters or work in Clone/CopyFrom or effect resolution.
    public CombatSnapshot CaptureSnapshot()
    {
        var attrs = new Attribute[EntityCount][];
        for (int i = 0; i < attrs.Length; i++) attrs[i] = attributes[i].Entries.ToArray();
        var listeners = new int[(int)EventType.Count][];
        for (int i = 0; i < listeners.Length; i++) listeners[i] = Subscribers((EventType)i).ToArray();
        static RandomStreamSnapshot Random(Pcg32 rng)
        {
            var (state, increment) = rng.Snapshot;
            return new(state, increment);
        }
        return new()
        {
            Entities = entities.Span.ToArray(), Creatures = creatures.Span.ToArray(),
            Cards = cards.Span.ToArray(), OwnedSlots = owned.Select(b => b.Span.ToArray()).ToArray(),
            Attributes = attrs, Piles = piles.Select(b => b.Span.ToArray()).ToArray(),
            EnemyIds = enemyIds.Span.ToArray(), Subscribers = listeners, Effects = effects.Span.ToArray(),
            PlayerId = PlayerId, Player = Player, Turn = Turn, IsPlayerTurn = IsPlayerTurn,
            Outcome = Outcome, PendingDecision = PendingDecision,
            DeckRng = Random(DeckRng), EnemyRng = Random(EnemyRng), EffectRng = Random(EffectRng)
        };
    }

    /// <summary>Restore a started combat, including a queued or suspended continuation.
    /// Requires the same immutable definitions. Validates structure, not the historical
    /// reachability of arbitrary user-edited data. Does not resolve effects or register
    /// entities again. The caller must keep the snapshot unchanged during this call.</summary>
    public static CombatState RestoreSnapshot(CombatSnapshot snapshot, GameData data)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(data);
        ValidateSnapshot(snapshot, data);
        var s = new CombatState
        {
            PlayerId = snapshot.PlayerId, Player = snapshot.Player, Turn = snapshot.Turn,
            IsPlayerTurn = snapshot.IsPlayerTurn, Outcome = snapshot.Outcome,
            PendingDecision = snapshot.PendingDecision,
            DeckRng = Pcg32.Restore(snapshot.DeckRng.State, snapshot.DeckRng.Increment),
            EnemyRng = Pcg32.Restore(snapshot.EnemyRng.State, snapshot.EnemyRng.Increment),
            EffectRng = Pcg32.Restore(snapshot.EffectRng.State, snapshot.EffectRng.Increment)
        };
        static void Install<T>(Buffer<T> buffer, T[] values) where T : struct
        {
            buffer.Ensure(values.Length);
            Array.Copy(values, buffer.Items, values.Length);
            buffer.Count = values.Length;
        }
        Install(s.entities, snapshot.Entities);
        Install(s.creatures, snapshot.Creatures);
        Install(s.cards, snapshot.Cards);
        Install(s.enemyIds, snapshot.EnemyIds);
        Install(s.effects, snapshot.Effects);
        for (int i = 0; i < s.owned.Length; i++) Install(s.owned[i], snapshot.OwnedSlots[i]);
        for (int i = 0; i < s.piles.Length; i++) Install(s.piles[i], snapshot.Piles[i]);
        s.attributes = new Attributes[snapshot.Entities.Length];
        for (int id = 0; id < s.EntityCount; id++)
            foreach (var attr in snapshot.Attributes[id])
                s.attributes[id].GetOrAdd(attr.Type) = attr.Value;
        for (int i = 0; i < snapshot.Subscribers.Length; i++)
            foreach (int id in snapshot.Subscribers[i]) s.Subscribe((EventType)i, id);
        return s;
    }

    private static void ValidateSnapshot(CombatSnapshot s, GameData data)
    {
        static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool valid, string message)
        {
            if (!valid) throw new InvalidDataException("Invalid combat snapshot: " + message);
        }
        Require(s.Entities is not null && s.Creatures is not null && s.Cards is not null &&
            s.OwnedSlots is not null && s.Attributes is not null && s.Piles is not null &&
            s.EnemyIds is not null && s.Subscribers is not null && s.Effects is not null, "Missing array.");
        int n = s.Entities.Length;
        Require(s.Attributes.Length == n && s.OwnedSlots.Length == 10 && s.Piles.Length == 6 &&
            s.Subscribers.Length == (int)EventType.Count, "Wrong table size.");
        Require(s.OwnedSlots.All(a => a is not null) && s.Attributes.All(a => a is not null) &&
            s.Piles.All(a => a is not null) && s.Subscribers.All(a => a is not null), "Null table row.");
        Require(s.OwnedSlots.Take((int)EntityType.Relic).All(a => a.Length == 0), "Unexpected owned slot table.");
        Require((long)s.Creatures.Length + s.Cards.Length + s.OwnedSlots.Sum(a => (long)a.Length) == n,
            "Allocation cursors do not match entity count.");
        Require(s.Turn > 0 && Enum.IsDefined(s.Outcome), "Invalid turn or outcome.");
        Require((s.DeckRng.Increment & 1UL) != 0 && (s.EnemyRng.Increment & 1UL) != 0 &&
            (s.EffectRng.Increment & 1UL) != 0, "Invalid random stream.");

        bool Live(int id) => (uint)id < (uint)n && s.Entities[id].Type != EntityType.None;
        bool Type(int id, EntityType type) => Live(id) && s.Entities[id].Type == type;
        bool CreatureType(EntityType type) => type is EntityType.Player or EntityType.Enemy or EntityType.Pet;
        bool HistoricalId(int id) => id >= -1 && id < n;
        Require(Type(s.PlayerId, EntityType.Player), "Missing player.");
        var lastSlot = Enumerable.Repeat(-1, 10).ToArray();
        var enemies = new List<int>();
        var players = 0;
        for (int id = 0; id < n; id++)
        {
            var e = s.Entities[id];
            Require(Enum.IsDefined(e.Type), $"Unknown entity type at {id}.");
            if (e.Type == EntityType.None)
            {
                Require(e.Equals(default(Entity)) && s.Attributes[id].Length == 0, $"Invalid tombstone {id}.");
                continue;
            }

            var kind = CreatureType(e.Type) ? EntityType.Player : e.Type;
            int slots = kind switch
            {
                EntityType.Player => s.Creatures.Length,
                EntityType.Card => s.Cards.Length,
                _ => s.OwnedSlots[(int)kind].Length
            };
            Require((uint)e.DataIndex < (uint)slots && e.DataIndex > lastSlot[(int)kind],
                $"Missing, duplicated or out-of-order typed slot at {id}.");
            lastSlot[(int)kind] = e.DataIndex;
            if (CreatureType(e.Type) || e.Type == EntityType.Card)
                Require(e.OwnerId == InvalidEntityId, $"Unexpected owner of {id}.");
            else
                Require(e.OwnerId >= 0 && e.OwnerId < id && Live(e.OwnerId), $"Invalid owner of {id}.");

            try
            {
                switch (e.Type)
                {
                    case EntityType.Player: players++; Require(id == s.PlayerId, "Multiple players."); break;
                    case EntityType.Enemy: enemies.Add(id); _ = data.Enemy(e.DefinitionId); break;
                    case EntityType.Card:
                        var card = s.Cards[e.DataIndex];
                        Require(Enum.IsDefined(card.Pile), $"Invalid card pile at {id}.");
                        _ = data.Card(e.DefinitionId, card.Upgraded);
                        break;
                    case EntityType.Buff:
                        Require(CreatureType(s.Entities[e.OwnerId].Type), $"Buff owner is not a creature at {id}.");
                        _ = data.Buff(e.DefinitionId); break;
                    // No complete player/pet/relic/potion/enhancement/modifier
                    // definition registries in Core. Keep opaque IDs; registered
                    // event bindings are checked below.
                }
            }
            catch (KeyNotFoundException ex)
            {
                throw new InvalidDataException($"Unknown definition on entity {id}.", ex);
            }
            if (CreatureType(e.Type))
            {
                var c = s.Creatures[e.DataIndex];
                Require(c.MaxHp > 0 && c.Hp >= 0 && c.Hp <= c.MaxHp && c.Block >= 0 &&
                    c.Weak >= 0 && c.Vulnerable >= 0, $"Invalid creature values at {id}.");
            }
            var types = new HashSet<AttributeType>();
            foreach (var attr in s.Attributes[id])
                Require(attr.Type != AttributeType.None && Enum.IsDefined(attr.Type) && types.Add(attr.Type),
                    $"Invalid or duplicated attribute at {id}.");
        }
        Require(players == 1 && enemies.SequenceEqual(s.EnemyIds), "Player or enemy index mismatch.");

        var seen = new HashSet<int>();
        Require(s.Piles[(int)PileType.None].Length == 0, "None pile must be empty.");
        for (int i = 1; i < s.Piles.Length; i++)
            foreach (int id in s.Piles[i])
                Require(Type(id, EntityType.Card) && s.Cards[s.Entities[id].DataIndex].Pile == (PileType)i &&
                    seen.Add(id), $"Invalid or duplicate pile entry {id}.");
        for (int id = 0; id < n; id++)
            if (Type(id, EntityType.Card))
                Require(seen.Contains(id) == (s.Cards[s.Entities[id].DataIndex].Pile != PileType.None),
                    $"Missing pile entry for {id}.");

        for (int i = 0; i < s.Subscribers.Length; i++)
        {
            seen.Clear();
            foreach (int id in s.Subscribers[i])
                Require(Live(id) && seen.Add(id) && data.EventDefinition(s.Entities[id])?.Find((EventType)i) is not null,
                    $"Invalid subscriber {id} for {(EventType)i}.");
        }

        // Stale historical source/target references may be intentional (e.g.
        // replaying an attack against a now-dead enemy, queued deleted listener).
        foreach (var effect in s.Effects)
        {
            Require(effect.Type != EffectType.None && Enum.IsDefined(effect.Type) &&
                HistoricalId(effect.SourceId) && effect.TargetId >= -3 && effect.TargetId < n,
                "Invalid queued effect or entity reference.");
            var evt = effect.Event;
            Require(Enum.IsDefined(evt.Type) && evt.Type != EventType.Count && HistoricalId(evt.SourceId) &&
                HistoricalId(evt.TargetId) && HistoricalId(evt.CardId), "Invalid queued event.");
            if (effect.Type == EffectType.InvokeEventHandler)
                Require((int)evt.Type >= (int)EventType.AfterDamageApplied, "Queued calculation handler.");
            try
            {
                switch (effect.Type)
                {
                    case EffectType.Specialized: _ = data.Specialized(effect.SecondaryValue); break;
                    case EffectType.ApplyBuff:
                        _ = data.Buff(effect.SecondaryValue);
                        Require(effect.Value > 0, "Invalid buff amount."); break;
                    case EffectType.CreateCard:
                        _ = data.Card(effect.Value, (effect.SecondaryValue & 256) != 0);
                        Require(((PileType)(effect.SecondaryValue & 255) is PileType.Hand or PileType.Draw or PileType.Discard or PileType.Exhaust) &&
                            ((uint)effect.SecondaryValue >> 16) > 0 && (effect.SecondaryValue & 0xFE00) == 0,
                            "Invalid generated-card operands.");
                        break;
                    case EffectType.CopyCard:
                        Require((uint)effect.Value < 6 && Type(effect.SourceId, EntityType.Card), "Invalid card copy."); break;
                    case EffectType.MoveSelectedCards:
                        var d = CardSelection.Decode(effect);
                        Require(d.Remaining > 0 && ValidRoute(d) && (effect.SecondaryValue & ~0x1FFFF) == 0, "Invalid queued selection."); break;
                }
            }
            catch (KeyNotFoundException ex) { throw new InvalidDataException("Unknown queued effect definition.", ex); }
        }
        var pending = s.PendingDecision;
        Require(Enum.IsDefined(pending.Type), "Unknown decision type.");
        if (pending.Type == DecisionType.None)
            Require(pending == default, "Inactive decision contains data.");
        else
        {
            Require(Live(pending.SourceEntityId) && pending.Remaining > 0 && ValidRoute(pending), "Invalid pending decision.");
            bool selectable = s.Piles[(int)pending.SourcePile].Any(id => !pending.Upgrade || !s.Cards[s.Entities[id].DataIndex].Upgraded)
                && (pending.Upgrade || pending.DestinationPile != PileType.Hand || s.Piles[(int)PileType.Hand].Length < 10);
            Require(selectable || pending.Optional, "Pending selection has no legal choice.");
        }
        var player = s.Creatures[s.Entities[s.PlayerId].DataIndex];
        bool enemyAlive = enemies.Any(id => s.Creatures[s.Entities[id].DataIndex].Hp > 0);
        Require(s.Outcome == (player.Hp <= 0 ? CombatOutcome.Defeat : enemyAlive ? CombatOutcome.Ongoing : CombatOutcome.Victory),
            "Outcome contradicts creature HP.");
        if (s.Outcome != CombatOutcome.Ongoing)
            Require(s.Effects.Length == 0 && pending.Type == DecisionType.None, "Terminal continuation.");
        if (s.Effects.Length == 0 && pending.Type == DecisionType.None)
            Require(s.Piles[(int)PileType.Play].Length == 0, "Unfinalized Play pile.");
    }

    private static bool ValidRoute(PendingDecision d) => d.Upgrade
        ? d.SourcePile == PileType.Hand && d.DestinationPile == PileType.Hand && !d.Optional && d.Remaining == 1
        : (d.SourcePile is PileType.Hand or PileType.Discard or PileType.Exhaust) &&
          (d.DestinationPile is PileType.Hand or PileType.Discard or PileType.Exhaust or PileType.Draw) &&
          d.SourcePile != d.DestinationPile;
}
