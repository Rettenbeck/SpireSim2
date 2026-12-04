using SpireSim2.Core;
using Xunit;

// Test-only checks. None is a legitimate zone (e.g. played powers).
internal static class CombatStateAudit
{
    internal static CombatAction[] Actions(CombatSimulator sim, CombatState s)
    {
        int count = sim.GetLegalActions(s, Span<CombatAction>.Empty);
        var actions = new CombatAction[count];
        Assert.Equal(count, sim.GetLegalActions(s, actions));
        Assert.Equal(count, actions.Distinct().Count());
        foreach (var action in actions) Assert.True(sim.IsLegal(s, action));
        var prefix = new CombatAction[Math.Min(1, count)];
        Assert.Equal(count, sim.GetLegalActions(s, prefix));
        Assert.Equal(actions.Take(prefix.Length).ToArray(), prefix);
        // Independent candidate enumeration, including invalid IDs and targets.
        var candidates = new HashSet<CombatAction> { new(ActionType.EndTurn), new(ActionType.FinishSelection) };
        for (int id = -1; id <= s.EntityCount; id++)
        {
            candidates.Add(new(ActionType.SelectCard, id));
            candidates.Add(new(ActionType.PlayCard, id));
            for (int target = 0; target < s.EntityCount; target++)
                if (s.IsAlive(target) && s.GetEntity(target).Type == EntityType.Enemy)
                    candidates.Add(new(ActionType.PlayCard, id, target));
        }
        Assert.True(candidates.Where(a => sim.IsLegal(s, a)).ToHashSet().SetEquals(actions));
        return actions;
    }

    internal static void Validate(CombatSimulator sim, CombatState s)
    {
        var seen = new HashSet<int>();
        foreach (var pile in Enum.GetValues<PileType>())
        {
            if (pile == PileType.None) { Assert.Empty(s.Pile(pile).ToArray()); continue; }
            foreach (int id in s.Pile(pile))
            {
                Assert.True(s.IsAlive(id));
                Assert.Equal(EntityType.Card, s.GetEntity(id).Type);
                Assert.Equal(pile, s.Card(id).Pile);
                Assert.True(seen.Add(id), $"Duplicate card {id}");
            }
        }
        Assert.Equal(Enumerable.Range(0,s.EntityCount).Where(i=>s.IsAlive(i)&&s.GetEntity(i).Type==EntityType.Enemy).ToArray(),s.EnemyIds.ToArray());
        var slots = new HashSet<(EntityType, int)>();
        for (int id = 0; id < s.EntityCount; id++)
        {
            if (!s.IsAlive(id)) continue;
            var e = s.GetEntity(id);
            // Creature types share one typed buffer.
            var kind = e.Type is EntityType.Player or EntityType.Enemy or EntityType.Pet ? EntityType.Player : e.Type;
            Assert.True(e.DataIndex >= 0 && slots.Add((kind, e.DataIndex)));
            if (e.Type == EntityType.Card) Assert.Equal(s.Card(id).Pile != PileType.None, seen.Contains(id));
            if (e.Type == EntityType.Player) Assert.Equal(id, s.PlayerId);
            if (e.Type is EntityType.Buff or EntityType.Relic or EntityType.Potion or EntityType.Enhancement or EntityType.Modifier)
            {
                // Owners precede children because IDs are never reused.
                Assert.True(s.IsAlive(e.OwnerId) && e.OwnerId < id);
            }
            else Assert.Equal(CombatState.InvalidEntityId, e.OwnerId);
        }
        for (int t = 0; t < (int)EventType.Count; t++)
        {
            var subscribers = s.Subscribers((EventType)t).ToArray();
            Assert.Equal(subscribers.Length, subscribers.Distinct().Count());
            foreach (int id in subscribers) Assert.True(s.IsAlive(id));
        }
        var actions = Actions(sim, s);
        if (s.Outcome != CombatOutcome.Ongoing)
        {
            Assert.Empty(actions);
            Assert.Equal(0, s.EffectCount);
            Assert.Equal(DecisionType.None, s.PendingDecision.Type);
        }
        if (s.EffectCount == 0 && s.PendingDecision.Type == DecisionType.None)
            Assert.Empty(s.Pile(PileType.Play).ToArray());
        if (s.PendingDecision.Type != DecisionType.None)
        {
            Assert.True(s.PendingDecision.Remaining > 0);
            Assert.True(s.IsAlive(s.PendingDecision.SourceEntityId));
            Assert.NotEmpty(actions);
            Assert.All(actions, a => Assert.True(a.Type is ActionType.SelectCard or ActionType.FinishSelection));
        }
    }

    internal static void Equal(CombatState a, CombatState b)
    {
        Assert.Equal(a.EntityCount, b.EntityCount);
        Assert.Equal(a.EnemyIds.ToArray(),b.EnemyIds.ToArray());
        Assert.Equal(a.PlayerId, b.PlayerId);
        Assert.Equal(a.Player, b.Player);
        Assert.Equal(a.Turn, b.Turn);
        Assert.Equal(a.IsPlayerTurn, b.IsPlayerTurn);
        Assert.Equal(a.Outcome, b.Outcome);
        Assert.Equal(a.PendingDecision, b.PendingDecision);
        Assert.Equal(a.Effects.ToArray(), b.Effects.ToArray());
        foreach (var pile in Enum.GetValues<PileType>()) Assert.Equal(a.Pile(pile).ToArray(), b.Pile(pile).ToArray());
        for (int t = 0; t < (int)EventType.Count; t++) Assert.Equal(a.Subscribers((EventType)t).ToArray(), b.Subscribers((EventType)t).ToArray());
        for (int id = 0; id < a.EntityCount; id++)
        {
            Assert.Equal(a.IsAlive(id), b.IsAlive(id));
            if (!a.IsAlive(id)) continue;
            var e = a.GetEntity(id);
            Assert.Equal(e, b.GetEntity(id));
            switch (e.Type)
            {
                case EntityType.Card: Assert.Equal(a.Card(id), b.Card(id)); break;
                case EntityType.Player: case EntityType.Enemy: case EntityType.Pet:
                    Assert.Equal(a.Creature(id), b.Creature(id)); break;
                default: Assert.Equal(a.Owned(id), b.Owned(id)); break;
            }
            Assert.Equal(a.Attributes(id).Count, b.Attributes(id).Count);
            foreach (var attr in Enum.GetValues<AttributeType>())
            {
                Assert.Equal(a.Attributes(id).Exists(attr), b.Attributes(id).Exists(attr));
                Assert.Equal(a.Attributes(id).GetOrDefault(attr), b.Attributes(id).GetOrDefault(attr));
            }
        }
        // Value copies: comparison must not advance the actual combat streams.
        Assert.Equal(a.DeckRng, b.DeckRng);
        Assert.Equal(a.EnemyRng, b.EnemyRng);
        Assert.Equal(a.EffectRng, b.EffectRng);
        CompareRng(a.DeckRng, b.DeckRng);
        CompareRng(a.EnemyRng, b.EnemyRng);
        CompareRng(a.EffectRng, b.EffectRng);
    }

    private static void CompareRng(Pcg32 a, Pcg32 b)
    {
        for (int i = 0; i < 16; i++) Assert.Equal(a.NextUInt(), b.NextUInt());
    }
}
