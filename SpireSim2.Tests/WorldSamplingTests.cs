using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class WorldSamplingTests
{
    private static (CombatSimulator sim, CombatState s) Setup(int draws = 3)
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, 80);
        s.CreateCreature(EntityType.Enemy, 0, 40);
        sim.StartCombat(s);
        int card = s.CreateCard((int)CardId.Strike, PileType.Hand, true);
        s.Attributes(card).GetOrAdd(AttributeType.BonusDamage) = 2;
        s.CreateCard((int)CardId.Defend, PileType.Discard);
        for (int i = 0; i < draws; i++)
            s.CreateCard((int)(i % 3 == 0 ? CardId.Strike : i % 3 == 1 ? CardId.Defend : CardId.Bash), PileType.Draw);
        return (sim, s);
    }

    private static (CombatSimulator sim, CombatState s) Scenario(bool pending, ulong seed = 50)
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(seed);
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

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ReusableSamplingMatchesOwnedSamplingAtEveryKnowledgeLevel(int knownCount)
    {
        var (sim, s) = Setup();
        var known = new Dictionary<int, int>();
        // Middle, then bottom, then top: tests noncontiguous unknown positions.
        foreach (int i in new[] { 1, 0, 2 }.Take(knownCount))
            known.Add(i, s.Pile(PileType.Draw)[i]);
        var before = s.Clone();
        var o = new CombatObservation(sim, s, known);
        var workspace = new WorldSamplingWorkspace();
        var first = workspace.Sample(o, 0);
        var orders = new HashSet<string>();
        for (ulong seed = 0; seed < 64; seed++)
        {
            var sample = workspace.Sample(o, seed);
            Assert.Same(first, sample);
            CombatStateAudit.Equal(o.Sample(seed), sample);
            Assert.Equal(o.LegalActions.ToArray(), CombatStateAudit.Actions(sim, sample));
            foreach (var pair in known) Assert.Equal(pair.Value, sample.Pile(PileType.Draw)[pair.Key]);
            orders.Add(string.Join(",", sample.Pile(PileType.Draw).ToArray()));
            // Mutate the borrowed state before its next reinitialization.
            sample.DrawTop();
            sample.Player.Energy = -5;
            sample.DeckRng.NextUInt(); sample.EnemyRng.NextUInt(); sample.EffectRng.NextUInt();
        }
        Assert.Equal(knownCount == 0 ? 6 : knownCount == 1 ? 2 : 1, orders.Count);
        CombatStateAudit.Equal(before, s);
    }

    [Fact]
    public void ReuseAcrossObservationsWithGrowingAndShrinkingDrawPiles()
    {
        var (sim, a) = Setup(0);
        var (_, b) = Setup(80);
        var (_, c) = Setup(1);
        // Same immutable definitions drive all three fixtures.
        sim.ApplyBuff(b, b.PlayerId, (int)BuffId.FeelNoPain, 3);
        int gone = b.CreateCard((int)CardId.Strike, PileType.Hand);
        b.DeleteEntity(gone);
        var oa = new CombatObservation(sim, a);
        var ob = new CombatObservation(sim, b, new Dictionary<int, int> { [79] = b.Pile(PileType.Draw)[79] });
        var oc = new CombatObservation(sim, c);
        var workspace = new WorldSamplingWorkspace();
        var first = workspace.Sample(oa, 7);
        foreach (var obs in new[] { ob, oa, oc, ob, oc, oa })
        {
            var sample = workspace.Sample(obs, 123);
            Assert.Same(first, sample);
            CombatStateAudit.Equal(obs.Sample(123), sample);
            // Grow typed buffers and modify sparse attributes, then reset from
            // a smaller observation (possibly with no draw pile at all).
            int x = sample.CreateCard((int)CardId.Strike, PileType.Hand);
            sample.Attributes(x).GetOrAdd(AttributeType.AttackDamage) = 11;
            sample.Attributes(sample.PlayerId).GetOrAdd(AttributeType.Thorns) = 9;
            sample.DeleteEntity(x);
        }
        CombatStateAudit.Equal(oa.Sample(7), workspace.Sample(oa, 7));
    }

    [Fact]
    public void SamplesAndObservationsRemainIndependentOfBorrowedMutations()
    {
        var (sim, s) = Setup();
        int hand = s.Pile(PileType.Hand)[0];
        int listener = s.CreateCard((int)CardId.HowlFromBeyond, PileType.Discard);
        sim.RegisterEntity(s, listener);
        sim.ApplyBuff(s, s.PlayerId, (int)BuffId.FeelNoPain, 3);
        var before = s.Clone();
        var observation = new CombatObservation(sim, s);
        var expected = observation.Sample(7);
        var first = new WorldSamplingWorkspace();
        var second = new WorldSamplingWorkspace();
        var a = first.Sample(observation, 7);
        var b = second.Sample(observation, 7);
        Assert.NotSame(a, b); Assert.NotSame(a, expected);
        a.Attributes(hand).Get(AttributeType.BonusDamage) = 99;
        a.DeleteEntity(listener);
        a.DeleteEntity(a.EnemyIds[0]);
        for (int i = 0; i < 70; i++)
        {
            int card = a.CreateCard((int)CardId.Strike, PileType.Draw);
            a.Attributes(card).GetOrAdd(AttributeType.BlockValue) = i;
        }
        // External changes to original source do not change the observation.
        CombatStateAudit.Equal(before, s);
        s.DrawTop();
        s.Attributes(hand).Get(AttributeType.BonusDamage) = -2;
        CombatStateAudit.Equal(expected, b);
        CombatStateAudit.Equal(expected, observation.Sample(7));
        CombatStateAudit.Equal(expected, first.Sample(observation, 7));
        CombatStateAudit.Equal(expected, b);
    }

    [Fact]
    public void ReuseDoesNotExposeHiddenOrderOrGameRng()
    {
        var (sim, a) = Setup();
        var b = a.Clone();
        int id = b.Pile(PileType.Draw)[0];
        int known = b.Pile(PileType.Draw)[1];
        // Exchange unknown bottom/top while retaining the known middle slot.
        int top = b.Pile(PileType.Draw)[2];
        b.MoveCard(id, PileType.None); b.MoveCard(known, PileType.None); b.MoveCard(top, PileType.None);
        b.MoveCard(top, PileType.Draw); b.MoveCard(known, PileType.Draw); b.MoveCard(id, PileType.Draw);
        b.DeckRng = new Pcg32(19, 1); b.EnemyRng = new Pcg32(19, 2); b.EffectRng = new Pcg32(19, 3);
        var positions = new Dictionary<int, int> { [1] = known };
        var oa = new CombatObservation(sim, a, positions);
        var ob = new CombatObservation(sim, b, positions);
        var workspace = new WorldSamplingWorkspace();
        for (ulong seed = 0; seed < 32; seed++)
        {
            var frozen = workspace.Sample(oa, seed).Clone();
            CombatStateAudit.Equal(frozen, workspace.Sample(ob, seed));
        }
    }

    [Fact]
    public void PendingAndTerminalTrajectoriesCanBeResampledExactly()
    {
        var (sim, s) = Scenario(true);
        var before = s.Clone();
        int top = s.Pile(PileType.Draw)[^1];
        var o = new CombatObservation(sim, s, new Dictionary<int, int> { [s.Pile(PileType.Draw).Length - 1] = top });
        var workspace = new WorldSamplingWorkspace();
        int terminals = 0;
        for (ulong seed = 0; seed < 8; seed++)
        {
            var fresh = o.Sample(seed);
            var borrowed = workspace.Sample(o, seed);
            Assert.Equal(DecisionType.SelectCard, borrowed.PendingDecision.Type);
            var rng = new Pcg32(seed, 17);
            for (int i = 0; i < 256; i++)
            {
                CombatStateAudit.Equal(fresh, borrowed);
                if (fresh.Outcome != CombatOutcome.Ongoing) { terminals++; break; }
                var actions = new CombatAction[sim.GetLegalActions(fresh, Span<CombatAction>.Empty)];
                sim.GetLegalActions(fresh, actions);
                var action = actions[rng.NextInt(actions.Length)];
                sim.ApplyAction(fresh, action);
                sim.ApplyAction(borrowed, action);
            }
            CombatStateAudit.Equal(fresh, borrowed);
        }
        Assert.True(terminals > 0);
        CombatStateAudit.Equal(o.Sample(0), workspace.Sample(o, 0));
        CombatStateAudit.Equal(before, s);
    }

    [Fact]
    public void ShortScratchFailsBeforeMutatingDestination()
    {
        var (sim, s) = Setup();
        var o = new CombatObservation(sim, s);
        var dest = s.Clone();
        Assert.Throws<ArgumentException>(() => o.SampleInto(3, dest, new int[2]));
        CombatStateAudit.Equal(s, dest);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FreshAndReusableSearchAgreeForBothKeyModes(bool pending, bool mean)
    {
        var (sim, s) = Scenario(pending);
        var before = s.Clone();
        var search = new InformationSetMonteCarloTreeSearch(sim);
        var o = new CombatObservation(sim, s);
        foreach (var mode in Enum.GetValues<InformationKeyMode>())
        {
            var req = new InformationSearchRequest(o, new(600), new HpEvaluator(), RecommendByMean: mean)
            { KeyMode = mode };
            var a = search.SearchWithDiagnostics(req with { SamplingMode = WorldSamplingMode.FreshClone }, true);
            var b = search.SearchWithDiagnostics(req, true);
            EqualResult(a.Result, b.Result);
            EqualResult(b.Result, search.Search(req));
            Assert.Equal(a.Depths, b.Depths); Assert.Equal(a.RootEdges, b.RootEdges);
            Assert.Equal(a.Samples, b.Samples); Assert.Equal(a.TreeActions, b.TreeActions);
            Assert.Equal(a.RolloutActions, b.RolloutActions); Assert.Equal(a.KeyCalls, b.KeyCalls);
            Assert.Equal(a.KeyHits, b.KeyHits); Assert.Equal(a.KeyMisses, b.KeyMisses);
            Assert.Equal(a.KeyCharacters, b.KeyCharacters); Assert.Equal(a.KeyIntegers, b.KeyIntegers);
            Assert.Equal(a.TerminalTransitions, b.TerminalTransitions);
            Assert.Equal(a.UnsupportedTransitions, b.UnsupportedTransitions);
        }
        CombatStateAudit.Equal(before, s);
    }

    [Fact]
    public void FreshAndReusableSearchAgreeUnderLimitsAndCancellation()
    {
        var (sim, s) = Setup(0);
        var search = new InformationSetMonteCarloTreeSearch(sim);
        var o = new CombatObservation(sim, s);
        foreach (var limits in new[] { new MctsLimits(0), new MctsLimits(10, MaxActions: 1), new MctsLimits(10, MaxTrajectoryActions: 1) })
        {
            var req = new InformationSearchRequest(o, limits, new HpEvaluator());
            EqualResult(search.Search(req with { SamplingMode = WorldSamplingMode.FreshClone }), search.Search(req));
        }
        var normal = new InformationSearchRequest(o, new(10), new HpEvaluator());
        var cancelled = new CancellationToken(true);
        EqualResult(search.Search(normal with { SamplingMode = WorldSamplingMode.FreshClone }, cancelled), search.Search(normal, cancelled));
        var invalid = normal with { SamplingMode = (WorldSamplingMode)99 };
        Assert.Throws<ArgumentOutOfRangeException>(() => search.Search(invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => search.SearchWithDiagnostics(invalid));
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
