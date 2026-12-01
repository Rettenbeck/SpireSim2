using SpireSim2.Core;
using SpireSim2.GameData;
using Xunit;

public class InvariantTests
{
    private static (CombatSimulator sim, CombatState s, int enemy) Setup(ulong seed, int hp = 200)
    {
        var s = new CombatState(seed);
        s.CreateCreature(EntityType.Player, 0, 80);
        int enemy = s.CreateCreature(EntityType.Enemy, 0, hp);
        var sim = new CombatSimulator(StarterData.Create());
        sim.StartCombat(s);
        return (sim, s, enemy);
    }

    [Theory]
    [InlineData(1)] [InlineData(42)] [InlineData(123)] [InlineData(999)]
    [InlineData(2026)] [InlineData(65535)] [InlineData(8675309)] [InlineData(314159)]
    public void SeededLegalTrajectories(int seed)
    {
        var (sim, s, _) = Setup((ulong)seed);
        s.CreateCreature(EntityType.Enemy, 0, 100);
        var chooser = new Pcg32((ulong)seed, 99);
        CardId[] deck = { CardId.Strike, CardId.Defend, CardId.Bash, CardId.BurningPact,
            CardId.Anger, CardId.SwordBoomerang, CardId.ShrugItOff, CardId.FeelNoPain,
            CardId.DarkEmbrace, CardId.Juggernaut, CardId.Havoc, CardId.Rampage };
        for (int i = 0; i < 36; i++)
        {
            int id = s.CreateCard((int)deck[i % deck.Length], i < 5 ? PileType.Hand : PileType.Draw, i % 3 == 0);
            sim.RegisterEntity(s, id);
        }
        s.ShuffleDrawPile();
        var reuse = new CombatState();
        var trace = new List<string>();
        try
        {
            for (int step = 0; step < 100; step++)
            {
                CombatStateAudit.Validate(sim, s);
                var before = s.Clone();
                var actions = CombatStateAudit.Actions(sim, s);
                CombatStateAudit.Equal(before, s); // enumeration is pure
                if (actions.Length == 0) { Assert.NotEqual(CombatOutcome.Ongoing, s.Outcome); break; }
                var action = actions[chooser.NextInt(actions.Length)];
                trace.Add($"{step}: {action}");
                reuse.CopyFrom(s);
                CombatStateAudit.Equal(s, reuse);
                sim.ApplyAction(reuse, action);
                CombatStateAudit.Equal(before, s); // sibling mutation cannot leak
                sim.ApplyAction(s, action);
                CombatStateAudit.Equal(s, reuse);
                CombatStateAudit.Validate(sim, s);
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Seed {seed}; actions:\n{string.Join("\n", trace)}", ex);
        }
    }

    [Fact]
    public void PendingReplayBranchesAndReuse()
    {
        var (sim, s, _) = Setup(42);
        int h = s.CreateCard((int)CardId.Hologram, PileType.Hand);
        int a = s.CreateCard((int)CardId.Strike, PileType.Discard);
        int b = s.CreateCard((int)CardId.Defend, PileType.Discard);
        s.Attributes(h).GetOrAdd(AttributeType.Replay) = 1;
        sim.ApplyAction(s, new(ActionType.PlayCard, h));
        Assert.Equal(DecisionType.SelectCard, s.PendingDecision.Type);
        CombatStateAudit.Validate(sim, s);
        var snapshot = s.Clone();
        var left = s.Clone(); var right = s.Clone();
        sim.ApplyAction(left, new(ActionType.SelectCard, a));
        sim.ApplyAction(right, new(ActionType.SelectCard, b));
        Assert.Equal(PileType.Hand, left.Card(a).Pile);
        Assert.Equal(PileType.Discard, right.Card(a).Pile);
        CombatStateAudit.Equal(snapshot, s);
        CombatStateAudit.Validate(sim, left); CombatStateAudit.Validate(sim, right);
        left.CopyFrom(s);
        CombatStateAudit.Equal(s, left);
        sim.ApplyAction(left, new(ActionType.SelectCard, b));
        CombatStateAudit.Equal(right, left);
        sim.ApplyAction(left, new(ActionType.SelectCard, a));
        sim.ApplyAction(right, new(ActionType.SelectCard, a));
        CombatStateAudit.Equal(right, left);
        CombatStateAudit.Validate(sim, left);
    }

    [Fact]
    public void NestedEffectsCanBeCopiedAtEveryStep()
    {
        var (sim, s, _) = Setup(42);
        sim.ApplyBuff(s, s.PlayerId, (int)BuffId.FeelNoPain, 3);
        sim.ApplyBuff(s, s.PlayerId, (int)BuffId.DarkEmbrace, 1);
        sim.ApplyBuff(s, s.PlayerId, (int)BuffId.Juggernaut, 6);
        int c = s.CreateCard((int)CardId.BurningPact, PileType.Hand);
        int target = s.CreateCard((int)CardId.Defend, PileType.Hand);
        for (int i = 0; i < 8; i++) s.CreateCard((int)CardId.Strike, PileType.Draw);
        sim.ApplyAction(s, new(ActionType.PlayCard, c));
        sim.BeginAction(s, new(ActionType.SelectCard, target));
        var reuse = new CombatState();
        int steps = 0;
        while (s.EffectCount > 0 && s.PendingDecision.Type == DecisionType.None && s.Outcome == CombatOutcome.Ongoing)
        {
            Assert.True(++steps <= 100);
            CombatStateAudit.Validate(sim, s);
            var before = s.Clone();
            reuse.CopyFrom(s);
            Assert.True(sim.ResolveNext(reuse));
            CombatStateAudit.Equal(before, s);
            Assert.True(sim.ResolveNext(s));
            CombatStateAudit.Equal(s, reuse);
        }
        Assert.True(steps > 1);
        CombatStateAudit.Validate(sim, s);
    }

    [Fact]
    public void GrowthTombstonesAndShrinkingCopy()
    {
        var (sim, s, _) = Setup(123);
        int card = s.CreateCard((int)CardId.Strike, PileType.Hand);
        s.Attributes(card).GetOrAdd(AttributeType.AttackDamage) = 7;
        var original = s.Clone();
        var large = s.Clone();
        for (int i = 0; i < 160; i++)
        {
            int id = large.CreateCard((int)CardId.Defend, PileType.Draw);
            foreach (var attr in Enum.GetValues<AttributeType>())
                if (attr != AttributeType.None) large.Attributes(id).GetOrAdd(attr) = i;
            int child = large.CreateOwned(EntityType.Modifier, 0, id, i);
            if (i % 2 == 0) { large.DeleteEntity(id); Assert.False(large.IsAlive(child)); }
        }
        large.Attributes(card).Get(AttributeType.AttackDamage) = 99;
        sim.ApplyBuff(large, large.PlayerId, (int)BuffId.Juggernaut, 6);
        large.DeckRng.NextUInt(); large.EnemyRng.NextUInt(); large.EffectRng.NextUInt();
        CombatStateAudit.Equal(original, s);
        CombatStateAudit.Validate(sim, large);
        var copy = new CombatState(); copy.CopyFrom(large);
        CombatStateAudit.Equal(large, copy);
        large.CopyFrom(s);
        CombatStateAudit.Equal(s, large);
        int next = large.CreateCard((int)CardId.Defend, PileType.Draw);
        Assert.Equal(s.EntityCount, next);
        Assert.Equal(0, large.Attributes(next).Count);
        CombatStateAudit.Equal(original, s);
        large.CopyFrom(copy);
        CombatStateAudit.Equal(copy, large);
    }

    [Theory] [InlineData(true)] [InlineData(false)]
    public void TerminalStateHasNoContinuation(bool victory)
    {
        var (sim, s, enemy) = Setup(42, victory ? 1 : 200);
        if (victory)
        {
            int c = s.CreateCard((int)CardId.Strike, PileType.Hand);
            s.Attributes(c).GetOrAdd(AttributeType.Replay) = 2;
            sim.ApplyAction(s, new(ActionType.PlayCard, c, enemy));
        }
        else
        {
            s.Creature(s.PlayerId).Hp = 1;
            sim.ApplyAction(s, new(ActionType.EndTurn));
        }
        Assert.Equal(victory ? CombatOutcome.Victory : CombatOutcome.Defeat, s.Outcome);
        CombatStateAudit.Validate(sim, s);
        var copy = s.Clone();
        CombatStateAudit.Equal(s, copy);
        Assert.False(sim.ResolveNext(copy));
        Assert.Throws<InvalidOperationException>(() => sim.ApplyAction(copy, new(ActionType.EndTurn)));
        CombatStateAudit.Equal(s, copy);
    }
}
