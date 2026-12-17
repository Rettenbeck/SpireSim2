using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class ExactStateKeyTests
{
    private static (CombatSimulator sim, CombatState s) Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, 80);
        s.CreateCreature(EntityType.Enemy, 0, 40);
        s.CreateCreature(EntityType.Enemy, 0, 40);
        sim.StartCombat(s);
        s.CreateCard((int)CardId.Strike, PileType.Hand);
        s.CreateCard((int)CardId.Defend, PileType.Hand);
        s.CreateCard((int)CardId.Strike, PileType.Draw);
        s.CreateCard((int)CardId.Defend, PileType.Draw);
        sim.ApplyBuff(s, s.PlayerId, (int)BuffId.FeelNoPain, 2);
        return (sim, s);
    }

    private static ExactStateKey Key(CombatState s) => new ExactStateKeyBuffer().CreateProbe(s).Freeze();

    [Fact]
    public void ClonesAndCopyFromIgnoreOnlyStorageCapacityAndScratchTail()
    {
        var (_, s) = Setup();
        var before = s.Clone();
        var buffer = new ExactStateKeyBuffer();
        var first = buffer.CreateProbe(s).Freeze();
        var copy = s.Clone();
        Assert.Equal(first, Key(copy));
        Assert.Equal(first.GetHashCode(), Key(copy).GetHashCode());
        for (int i = 0; i < 100; i++) copy.CreateCard((int)CardId.Strike, PileType.Draw);
        Assert.NotEqual(first, buffer.CreateProbe(copy));
        copy.CopyFrom(s);
        Assert.Equal(first, buffer.CreateProbe(copy));
        Assert.Equal(first, Key(s));
        CombatStateAudit.Equal(before, s);
    }

    [Fact]
    public void HashCollisionsAndLengthDifferencesDoNotMergePayloads()
    {
        var a = new ExactStateKey(new[] { 1, 2, 3 }, 3, 42);
        var b = new ExactStateKey(new[] { 1, 2, 4 }, 3, 42);
        var c = new ExactStateKey(new[] { 1, 2, 3 }, 2, 42);
        var d = new ExactStateKey(new[] { 1, 2, 3, 0 }, 3, 42);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b); Assert.NotEqual(a, c); Assert.Equal(a, d);
        var set = new HashSet<ExactStateKey> { a, b, c, d };
        Assert.Equal(3, set.Count);
        var scratch = new[] { 7, 8 };
        var frozen = new ExactStateKey(scratch, 2, 123).Freeze();
        scratch[0] = 9;
        Assert.Equal(new[] { 7, 8 }, frozen.Tokens.ToArray());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void EveryRngStreamAndIncrementIsIncludedWithoutConsumingIt(int stream)
    {
        var (_, s) = Setup();
        var before = s.Clone();
        var a = s.Clone();
        switch (stream)
        {
            case 0: a.DeckRng.NextUInt(); break;
            case 1: a.EnemyRng.NextUInt(); break;
            default: a.EffectRng.NextUInt(); break;
        }
        Assert.NotEqual(Key(s), Key(a));
        a.CopyFrom(s);
        // Same seed but different PCG stream/increment.
        switch (stream)
        {
            case 0: a.DeckRng = new Pcg32(42, 17); break;
            case 1: a.EnemyRng = new Pcg32(42, 18); break;
            default: a.EffectRng = new Pcg32(42, 19); break;
        }
        Assert.NotEqual(Key(s), Key(a));
        Assert.Equal(new CompactInformationKeyBuffer().CreateProbe(s).Freeze(),
            new CompactInformationKeyBuffer().CreateProbe(a).Freeze());
        CombatStateAudit.Equal(before, s);
    }

    [Theory]
    [InlineData(PileType.Draw)]
    [InlineData(PileType.Hand)]
    [InlineData(PileType.Discard)]
    [InlineData(PileType.Exhaust)]
    [InlineData(PileType.Play)]
    public void AllOrderedPilesArePreserved(PileType pile)
    {
        var (_, s) = Setup();
        int a = s.CreateCard((int)CardId.Strike, pile);
        s.CreateCard((int)CardId.Defend, pile);
        var other = s.Clone();
        var counters = other.Player;
        other.MoveCard(a, PileType.None);
        other.MoveCard(a, pile);
        other.Player = counters;
        Assert.Equal(s.Card(a), other.Card(a));
        Assert.Equal(s.Player, other.Player);
        Assert.NotEqual(Key(s), Key(other));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    [InlineData(8)] [InlineData(9)] [InlineData(10)] [InlineData(11)]
    [InlineData(12)] [InlineData(13)] [InlineData(14)] [InlineData(15)]
    [InlineData(16)] [InlineData(17)]
    public void IndividualStateFieldsAreIncluded(int field)
    {
        var (_, s) = Setup();
        var b = s.Clone();
        int card = b.Pile(PileType.Hand)[0], enemy = b.EnemyIds[0];
        switch (field)
        {
            case 0: b.Turn++; break;
            case 1: b.Player.Energy++; break;
            case 2: b.Player.Stars++; break;
            case 3: b.Player.Dexterity++; break;
            case 4: b.Player.AttacksPlayedThisTurn++; break;
            case 5: b.Player.CardsExhaustedThisTurn++; break;
            case 6: b.Player.CardsExhaustedThisCombat++; break;
            case 7: b.Player.HpLossEventsThisTurn++; break;
            case 8: b.Player.HpLossEventsThisCombat++; break;
            case 9: b.Creature(enemy).Hp--; break;
            case 10: b.Creature(enemy).MaxHp++; break;
            case 11: b.Creature(enemy).Strength++; break;
            case 12: b.Creature(enemy).Block++; break;
            case 13: b.Creature(enemy).Vulnerable++; break;
            case 14: b.Creature(enemy).Weak++; break;
            case 15: b.SetUpgraded(card, true); break;
            case 16: b.Attributes(card).GetOrAdd(AttributeType.BonusDamage) = 0; break;
            case 17:
                for (int i = 0; i < b.EntityCount; i++)
                    if (b.IsAlive(i) && b.GetEntity(i).Type == EntityType.Buff) { b.Owned(i).Amount++; break; }
                break;
        }
        Assert.NotEqual(Key(s), Key(b));
    }

    [Fact]
    public void AttributePresenceUnknownTypesAndPhysicalOrderAreConservative()
    {
        var (_, s) = Setup();
        int id = s.Pile(PileType.Hand)[0];
        var b = s.Clone();
        b.Attributes(id).GetOrAdd((AttributeType)12345) = int.MinValue;
        Assert.NotEqual(Key(s), Key(b));
        b.CopyFrom(s);
        s.Attributes(id).GetOrAdd(AttributeType.BonusDamage) = 0;
        s.Attributes(id).GetOrAdd(AttributeType.EnergyCost) = -1;
        b.Attributes(id).GetOrAdd(AttributeType.EnergyCost) = -1;
        b.Attributes(id).GetOrAdd(AttributeType.BonusDamage) = 0;
        Assert.NotEqual(Key(s), Key(b));
        b.CopyFrom(s);
        Assert.Equal(Key(s), Key(b));
    }

    [Fact]
    public void TombstonesAndTypedAllocationCursorsAreIncluded()
    {
        var (_, s) = Setup();
        var a = s.Clone(); var b = s.Clone();
        int card = a.CreateCard((int)CardId.Strike);
        int buff = b.CreateOwned(EntityType.Buff, (int)BuffId.FeelNoPain, b.PlayerId, 1);
        Assert.Equal(card, buff);
        a.DeleteEntity(card); b.DeleteEntity(buff);
        Assert.Equal(a.EntityCount, b.EntityCount);
        Assert.NotEqual(Key(s), Key(a));
        Assert.NotEqual(Key(a), Key(b));
        Assert.Equal(Key(a), Key(a.Clone()));
    }

    [Fact]
    public void SubscriptionOrderIsNotNormalized()
    {
        var (sim, s) = Setup();
        int x = s.CreateCard((int)CardId.HowlFromBeyond, PileType.Discard);
        int y = s.CreateCard((int)CardId.HowlFromBeyond, PileType.Discard);
        var b = s.Clone();
        sim.RegisterEntity(s, x); sim.RegisterEntity(s, y);
        sim.RegisterEntity(b, y); sim.RegisterEntity(b, x);
        Assert.NotEqual(Key(s), Key(b));
    }

    [Fact]
    public void ExactKeySeparatesSuspendedEffectsAndSurvivesContinuation()
    {
        var (sim, s) = Setup();
        int strike = s.Pile(PileType.Hand)[0];
        var a = s.Clone(); var b = s.Clone();
        sim.BeginAction(a, new(ActionType.PlayCard, strike, a.EnemyIds[0]));
        sim.BeginAction(b, new(ActionType.PlayCard, strike, b.EnemyIds[1]));
        Assert.NotEqual(Key(a), Key(b));
        Assert.Equal(Key(a), Key(a.Clone()));
        var copy = a.Clone();
        sim.ResolveUntilDecision(a); sim.ResolveUntilDecision(copy);
        Assert.Equal(Key(a), Key(copy));
        int pact = s.CreateCard((int)CardId.BurningPact, PileType.Hand);
        sim.ApplyAction(s, new(ActionType.PlayCard, pact));
        Assert.Equal(DecisionType.SelectCard, s.PendingDecision.Type);
        var pending = Key(s);
        copy.CopyFrom(s);
        Assert.Equal(pending, Key(copy));
        int selected = s.Pile(PileType.Hand)[0];
        sim.ApplyAction(s, new(ActionType.SelectCard, selected));
        sim.ApplyAction(copy, new(ActionType.SelectCard, selected));
        Assert.NotEqual(pending, Key(s));
        Assert.Equal(Key(s), Key(copy));
    }

    [Fact]
    public void TargetAssignmentsCanConvergeButDiscardOrderingDoesNot()
    {
        var (sim, s) = Setup();
        int strike1 = s.Pile(PileType.Hand)[0];
        int strike2 = s.CreateCard((int)CardId.Strike, PileType.Hand);
        int enemy1 = s.EnemyIds[0], enemy2 = s.EnemyIds[1];
        var a = s.Clone(); var b = s.Clone(); var c = s.Clone();
        sim.ApplyAction(a, new(ActionType.PlayCard, strike1, enemy1));
        sim.ApplyAction(a, new(ActionType.PlayCard, strike2, enemy2));
        sim.ApplyAction(b, new(ActionType.PlayCard, strike1, enemy2));
        sim.ApplyAction(b, new(ActionType.PlayCard, strike2, enemy1));
        sim.ApplyAction(c, new(ActionType.PlayCard, strike2, enemy2));
        sim.ApplyAction(c, new(ActionType.PlayCard, strike1, enemy1));
        CombatStateAudit.Equal(a, b);
        Assert.Equal(Key(a), Key(b));
        Assert.NotEqual(Key(a), Key(c));
        var actions = CombatStateAudit.Actions(sim, a);
        Assert.Equal(actions, CombatStateAudit.Actions(sim, b));
        foreach (var action in actions)
        {
            var nextA = a.Clone(); var nextB = b.Clone();
            sim.ApplyAction(nextA, action); sim.ApplyAction(nextB, action);
            CombatStateAudit.Equal(nextA, nextB);
            Assert.Equal(Key(nextA), Key(nextB));
        }
    }

    [Fact]
    public void TerminalAndPrecombatStatesCanBeKeyed()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(42);
        int p = s.CreateCreature(EntityType.Player, 0, 1);
        int e = s.CreateCreature(EntityType.Enemy, 0, 6);
        var before = Key(s);
        sim.StartCombat(s);
        Assert.NotEqual(before, Key(s));
        int c = s.CreateCard((int)CardId.Strike, PileType.Hand);
        var a = s.Clone(); var b = s.Clone();
        sim.ApplyAction(a, new(ActionType.PlayCard, c, e));
        sim.ApplyAction(b, new(ActionType.EndTurn));
        Assert.Equal(CombatOutcome.Victory, a.Outcome);
        Assert.Equal(CombatOutcome.Defeat, b.Outcome);
        Assert.NotEqual(Key(a), Key(b));
        Assert.Equal(Key(a), Key(a.Clone()));
        Assert.True(s.IsAlive(p));
    }
}
