using System.Globalization;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class CompactInformationKeyTests
{
    private static (CombatSimulator sim, CombatState s) Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, 80);
        s.CreateCreature(EntityType.Enemy, 0, 40);
        sim.StartCombat(s);
        return (sim, s);
    }

    private static (CombatSimulator sim, CombatState s) Scenario(ulong world, bool pending)
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(world);
        s.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < 3; i++) s.CreateCreature(EntityType.Enemy, 0, 40);
        int pact = -1;
        foreach (var id in new[] { CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike,
            CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash, CardId.ShrugItOff,
            CardId.BurningPact, CardId.SwordBoomerang, CardId.FeelNoPain })
        {
            int card = s.CreateCard((int)id, PileType.Draw);
            if (id == CardId.BurningPact) pact = card;
        }
        s.ShuffleDrawPile();
        if (pending) { s.MoveCard(pact, PileType.None); s.MoveCard(pact, PileType.Draw); }
        sim.StartCombat(s);
        if (pending) sim.ApplyAction(s, new(ActionType.PlayCard, pact));
        return (sim, s);
    }

    // Independent conversion of the legacy token stream, not another traversal
    // of CombatState. Only attribute presence runs are compressed.
    private static void AssertMatchesReference(CombatState s, CompactInformationKeyBuffer buffer)
    {
        var reference = InformationKey.Create(s).Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => int.Parse(x, CultureInfo.CurrentCulture)).ToArray();
        const int headerSize = 11;
        var expected = new List<int>(reference.Take(headerSize));
        int pos = headerSize, entities = reference[2];
        int attrs = Enum.GetValues<AttributeType>().Length;
        for (int id = 0; id < entities; id++)
        {
            var type = (EntityType)reference[pos];
            int fields = type switch
            {
                EntityType.None => 1,
                EntityType.Player or EntityType.Enemy or EntityType.Pet => 9,
                EntityType.Card => 5,
                _ => 4
            };
            for (int i = 0; i < fields; i++) expected.Add(reference[pos++]);
            if (type == EntityType.None) continue;
            for (int first = 0; first < attrs; first += 32)
            {
                int slot = expected.Count;
                expected.Add(0);
                uint mask = 0;
                for (int i = 0; i < Math.Min(32, attrs - first); i++)
                {
                    if (reference[pos++] == 0) continue;
                    mask |= 1u << i;
                    expected.Add(reference[pos++]);
                }
                expected[slot] = unchecked((int)mask);
            }
        }
        // Visible piles, subscriptions and continuation are copied verbatim.
        expected.AddRange(reference.Skip(pos));
        Assert.Equal(expected.ToArray(), buffer.CreateProbe(s).Tokens.ToArray());
    }

    [Fact]
    public void PayloadMatchesVisibleFieldsAttributesTombstonesAndSubscriptions()
    {
        var (sim, s) = Setup();
        int a = s.CreateCard((int)CardId.Strike, PileType.Hand, true);
        int b = s.CreateCard((int)CardId.Defend, PileType.Discard);
        s.CreateCard((int)CardId.Defend, PileType.Exhaust);
        s.CreateCard((int)CardId.Bash, PileType.Draw);
        s.CreateCard((int)CardId.Strike, PileType.None);
        int deleted = s.CreateCard((int)CardId.Strike, PileType.Hand);
        s.DeleteEntity(deleted);
        int listener = s.CreateCard((int)CardId.HowlFromBeyond, PileType.Hand);
        sim.RegisterEntity(s, listener);
        sim.ApplyBuff(s, s.PlayerId, (int)BuffId.FeelNoPain, 3);
        s.CreateOwned(EntityType.Modifier, 4, a, -37);
        int pet = s.CreateCreature(EntityType.Pet, 3, 17);
        s.Creature(pet).Strength = -4;
        s.Creature(s.EnemyIds[0]).Weak = 2;
        s.Player.Stars = 2; s.Player.Dexterity = -1; s.Player.HpLossEventsThisCombat = 7;
        foreach (var type in Enum.GetValues<AttributeType>())
            if (type != AttributeType.None) s.Attributes(a).GetOrAdd(type) = (int)type - 5;
        s.Attributes(b).GetOrAdd(AttributeType.BonusDamage) = int.MinValue;
        s.Attributes(a).GetOrAdd(AttributeType.AttackDamage) = int.MaxValue;
        var buffer = new CompactInformationKeyBuffer();
        AssertMatchesReference(s, buffer);
        var before = buffer.CreateProbe(s).Freeze();
        // Sparse insertion order is irrelevant, presence (even zero) is not.
        s.Attributes(a).Remove(AttributeType.AttackDamage);
        s.Attributes(a).GetOrAdd(AttributeType.AttackDamage) = int.MaxValue;
        Assert.Equal(before, buffer.CreateProbe(s));
        s.Attributes(b).GetOrAdd(AttributeType.BlockValue) = 0;
        AssertMatchesReference(s, buffer);
        Assert.NotEqual(before, buffer.CreateProbe(s));
    }

    [Fact]
    public void PendingPayloadAndUnsupportedContextsMatchReferenceScope()
    {
        var (sim, s) = Scenario(50, true);
        Assert.Equal(DecisionType.SelectCard, s.PendingDecision.Type);
        var buffer = new CompactInformationKeyBuffer();
        AssertMatchesReference(s, buffer);
        var before = buffer.CreateProbe(s).Freeze();
        var action = new CombatAction(ActionType.SelectCard, s.Pile(PileType.Hand)[0]);
        sim.BeginAction(s, action);
        Assert.False(InformationKey.Supports(s));
        Assert.Throws<ArgumentException>(() => buffer.CreateProbe(s));
        Assert.Throws<ArgumentException>(() => InformationKey.Create(s));
        sim.ResolveUntilDecision(s);
        AssertMatchesReference(s, buffer);
        Assert.NotEqual(before, buffer.CreateProbe(s));
    }

    [Fact]
    public void HiddenOrderAndRngDoNotChangeProbeButRevealsDo()
    {
        var (_, s) = Setup();
        s.CreateCard((int)CardId.Strike, PileType.Draw);
        s.CreateCard((int)CardId.Defend, PileType.Draw);
        var other = s.Clone();
        int id = other.Pile(PileType.Draw)[0];
        other.MoveCard(id, PileType.None); other.MoveCard(id, PileType.Draw);
        other.DeckRng = new Pcg32(77, 1); other.EnemyRng = new Pcg32(77, 2); other.EffectRng = new Pcg32(77, 3);
        var buffer = new CompactInformationKeyBuffer();
        var first = buffer.CreateProbe(s).Freeze();
        Assert.Equal(first, buffer.CreateProbe(other));
        Assert.Equal(first.GetHashCode(), buffer.CreateProbe(other).GetHashCode());
        s.DrawTop(); other.DrawTop();
        AssertMatchesReference(s, buffer); AssertMatchesReference(other, buffer);
        var revealed = buffer.CreateProbe(s).Freeze();
        Assert.NotEqual(revealed, buffer.CreateProbe(other));
    }

    [Fact]
    public void PersistedKeysAreIndependentOfReusedGrowingAndShrinkingBuffer()
    {
        var (_, s) = Setup();
        var buffer = new CompactInformationKeyBuffer();
        s.CreateCard((int)CardId.Strike, PileType.Hand);
        var initial = s.Clone();
        var stored = buffer.CreateProbe(s).Freeze();
        var snapshot = stored.Tokens.ToArray();
        var dict = new Dictionary<CompactInformationKey, int> { [stored] = 1 };
        s.Player.Energy++;
        Assert.False(dict.ContainsKey(buffer.CreateProbe(s)));
        for (int i = 0; i < 180; i++) s.CreateCard((int)CardId.Defend, PileType.Draw);
        AssertMatchesReference(s, buffer);
        var big = buffer.CreateProbe(s).Freeze();
        dict.Add(big, 2);
        Assert.Equal(snapshot, stored.Tokens.ToArray());
        Assert.Equal(1, dict[buffer.CreateProbe(initial)]);
        Assert.Equal(2, dict[buffer.CreateProbe(s)]);
        Assert.Equal(snapshot, stored.Tokens.ToArray());
    }

    [Fact]
    public void SameHashNeverReplacesExactTokenEquality()
    {
        var a = new CompactInformationKey(new[] { 1, 2, 3 }, 3, 123);
        var b = new CompactInformationKey(new[] { 1, 2, 4 }, 3, 123);
        var shorter = new CompactInformationKey(new[] { 1, 2, 3 }, 2, 123);
        var same = new CompactInformationKey(new[] { 1, 2, 3, 999 }, 3, 123);
        var dict = new Dictionary<CompactInformationKey, int> { [a] = 1, [b] = 2, [shorter] = 3 };
        Assert.Equal(3, dict.Count);
        Assert.Equal(1, dict[same]); Assert.Equal(2, dict[b]); Assert.Equal(3, dict[shorter]);
        Assert.Equal(a, same); Assert.NotEqual(a, b); Assert.NotEqual(a, shorter);
    }

    [Fact]
    public void SeededLegalTrajectoriesMatchReferencePayload()
    {
        var buffer = new CompactInformationKeyBuffer();
        int checkedStates = 0;
        for (ulong seed = 0; seed < 8; seed++)
        {
            var (sim, s) = Scenario(50 + seed, (seed & 1) != 0);
            var rng = new Pcg32(seed, 17);
            for (int i = 0; i < 64 && s.Outcome == CombatOutcome.Ongoing; i++)
            {
                if (InformationKey.Supports(s)) { AssertMatchesReference(s, buffer); checkedStates++; }
                var actions = new CombatAction[sim.GetLegalActions(s, Span<CombatAction>.Empty)];
                sim.GetLegalActions(s, actions);
                sim.ApplyAction(s, actions[rng.NextInt(actions.Length)]);
            }
        }
        Assert.True(checkedStates > 8);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReferenceAndCompactSearchAgreeExactly(bool pending, bool mean)
    {
        var (sim, s) = Scenario(50, pending);
        var before = s.Clone();
        var request = new InformationSearchRequest(new(sim, s), new(600), new HpEvaluator(), RecommendByMean: mean);
        var engine = new InformationSetMonteCarloTreeSearch(sim);
        var compact = engine.SearchWithDiagnostics(request, true);
        var reference = engine.SearchWithDiagnostics(request with { KeyMode = InformationKeyMode.ReferenceString }, true);
        EqualResult(reference.Result, compact.Result);
        EqualResult(compact.Result, engine.Search(request));
        Assert.Equal(reference.Depths, compact.Depths);
        Assert.Equal(reference.RootEdges, compact.RootEdges);
        Assert.Equal(reference.KeyCalls, compact.KeyCalls);
        Assert.Equal(reference.KeyHits, compact.KeyHits);
        Assert.Equal(reference.KeyMisses, compact.KeyMisses);
        Assert.Equal(reference.TreeActions, compact.TreeActions);
        Assert.Equal(reference.RolloutActions, compact.RolloutActions);
        Assert.Equal(0L, compact.KeyCharacters); Assert.True(compact.KeyIntegers > 0);
        Assert.Equal(0L, reference.KeyIntegers); Assert.True(reference.KeyCharacters > 0);
        CombatStateAudit.Equal(before, s);
    }

    [Fact]
    public void BothModesAgreeForCutoffsCancellationAndEmptyBudget()
    {
        var (sim, s) = Setup();
        var engine = new InformationSetMonteCarloTreeSearch(sim);
        var root = new CombatObservation(sim, s);
        foreach (var limits in new[] { new MctsLimits(0), new MctsLimits(10, MaxTrajectoryActions: 1), new MctsLimits(10, MaxActions: 1) })
        {
            var request = new InformationSearchRequest(root, limits, new HpEvaluator());
            EqualResult(engine.Search(request), engine.Search(request with { KeyMode = InformationKeyMode.ReferenceString }));
        }
        var normal = new InformationSearchRequest(root, new(10), new HpEvaluator());
        var token = new CancellationToken(true);
        EqualResult(engine.Search(normal, token), engine.Search(normal with { KeyMode = InformationKeyMode.ReferenceString }, token));
        var invalid = normal with { KeyMode = (InformationKeyMode)99 };
        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Search(invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => engine.SearchWithDiagnostics(invalid));
    }

    private static void EqualResult(MctsResult a, MctsResult b)
    {
        Assert.Equal(a.Recommendation, b.Recommendation);
        Assert.Equal(a.MeanFitness, b.MeanFitness);
        Assert.Equal(a.RootActions, b.RootActions);
        Assert.Equal(a.CompletedIterations, b.CompletedIterations);
        Assert.Equal(a.IncompleteIterations, b.IncompleteIterations);
        Assert.Equal(a.Nodes, b.Nodes);
        Assert.Equal(a.Actions, b.Actions);
        Assert.Equal(a.Wins, b.Wins);
        Assert.Equal(a.Losses, b.Losses);
        Assert.Equal(a.StopReason, b.StopReason);
    }
}
