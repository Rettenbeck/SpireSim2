using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class RestrictedRolloutWeightTests
{
    private static (CombatSimulator Sim, CombatState State) Fixture(bool pending)
    {
        var sim = new CombatSimulator(StarterData.Create());
        var state = new CombatState(50);
        state.CreateCreature(EntityType.Player, 0, 80);
        state.CreateCreature(EntityType.Enemy, 0, 30);
        sim.StartCombat(state);
        int pact = state.CreateCard((int)CardId.BurningPact, PileType.Hand);
        state.CreateCard((int)CardId.Defend, PileType.Hand);
        state.CreateCard((int)CardId.Strike, PileType.Hand);
        foreach (var id in new[] { CardId.Strike, CardId.Bash, CardId.Defend, CardId.Strike })
            state.CreateCard((int)id, PileType.Draw);
        if (pending) sim.ApplyAction(state, new(ActionType.PlayCard, pact));
        return (sim, state);
    }

    private static CombatState HiddenVariant(CombatState state)
    {
        var other = state.Clone();
        int bottom = other.Pile(PileType.Draw)[0];
        other.MoveCard(bottom, PileType.None); other.MoveCard(bottom, PileType.Draw);
        other.DeckRng = new Pcg32(77, 1); other.EnemyRng = new Pcg32(77, 2);
        other.EffectRng = new Pcg32(77, 3);
        return other;
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(8, false)]
    [InlineData(16, false)]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(8, true)]
    [InlineData(16, true)]
    public void PimcAggregatesIndependentlyWeightedTreesAndIgnoresHiddenWorld(int weight, bool pending)
    {
        var (sim, state) = Fixture(pending); var before = state.Clone();
        var obs = new CombatObservation(sim, state);
        var req = new PimcRequest(obs, 3, new(100), new HpEvaluator(), 123,
            PimcAggregation.WorldMean) { RolloutWeight = weight };
        var pimc = new PimcSearch(sim); var mcts = new MonteCarloTreeSearch(sim);
        var r = pimc.Search(req);
        var sampling = new Pcg32(req.Seed, 41); var searching = new Pcg32(req.Seed, 43);
        var trees = new List<MctsResult>();
        for (int w = 0; w < req.Worlds; w++)
        {
            var sampled = obs.Sample(((ulong)sampling.NextUInt() << 32) | sampling.NextUInt());
            var tree = new MctsRequest(sampled, req.Limits, req.Evaluator,
                ((ulong)searching.NextUInt() << 32) | searching.NextUInt(), RandomTies: req.RandomTies);
            trees.Add(weight == 1 ? mcts.Search(tree) : mcts.SearchWithRolloutWeight(tree, weight));
        }
        Assert.Equal(3, r.CompleteWorlds);
        Assert.Equal(300L, r.CompletedIterations);
        Assert.Equal(trees.Sum(x => x.Actions), r.Actions);
        Assert.Equal(trees.Sum(x => (long)x.Wins), r.Wins);
        Assert.Equal(trees.Sum(x => (long)x.Losses), r.Losses);
        Assert.Equal(trees.Sum(x => (long)x.IncompleteIterations), r.IncompleteIterations);
        Assert.Equal(r.CompletedIterations, r.Wins + r.Losses);
        Assert.Equal(r.CompletedIterations, r.RootActions.Sum(a => a.Visits));
        foreach (var a in r.RootActions)
        {
            var stats = trees.Select(t => t.RootActions.Single(x => x.Action == a.Action)).ToArray();
            Assert.Equal(3, a.SampledWorlds);
            Assert.Equal(stats.Sum(x => (long)x.Visits), a.Visits);
            Assert.Equal(stats.Average(x => x.MeanFitness!.Value), a.MeanFitness!.Value);
        }
        Assert.Equal(r.RootActions.Max(x => x.MeanFitness), r.RootActions.Single(x => x.Action == r.Recommendation).MeanFitness);
        Equal(r, pimc.Search(req with { Observation = new(sim, HiddenVariant(state)) }));
        var visits = pimc.Search(req with { Aggregation = PimcAggregation.Visits });
        Assert.Equal(r.RootActions, visits.RootActions);
        Assert.Equal(visits.RootActions.Max(x => x.Visits), visits.RootActions.Single(x => x.Action == visits.Recommendation).Visits);
        if (weight == 1) Equal(r, pimc.Search(new(obs, 3, req.Limits, req.Evaluator, 123, PimcAggregation.WorldMean)));
        CombatStateAudit.Equal(before, state);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(8, false)]
    [InlineData(16, false)]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(8, true)]
    [InlineData(16, true)]
    public void IsmctsWeightedModesAndHiddenVariantsAgree(int weight, bool pending)
    {
        var (sim, state) = Fixture(pending); var before = state.Clone();
        var search = new InformationSetMonteCarloTreeSearch(sim);
        var req = new InformationSearchRequest(new(sim, state), new(200), new HpEvaluator()) { RolloutWeight = weight };
        var r = search.Search(req);
        Assert.Equal(200, r.CompletedIterations);
        Assert.Equal(0, r.IncompleteIterations);
        Assert.Equal(200, r.RootActions.Sum(a => a.Visits));
        Assert.Equal(200, r.Wins + r.Losses);
        Assert.True(sim.IsLegal(state, r.Recommendation!.Value));
        Equal(r, search.Search(req with { Root = new(sim, HiddenVariant(state)) }));
        Equal(r, search.Search(req with { SamplingMode = WorldSamplingMode.FreshClone }));
        Equal(r, search.Search(req with { KeyMode = InformationKeyMode.ReferenceString }));
        Equal(r, search.SearchWithDiagnostics(req).Result);
        if (weight == 1) Equal(r, search.Search(new(req.Root, req.Limits, req.Evaluator)));
        CombatStateAudit.Equal(before, state);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void IsmctsFirstRolloutUsesWeightAfterForcedPendingChoice(int weight)
    {
        // Only one root action: exhaust Defend, draw the lethal Strike.
        // Selection consumes no ISMCTS tie RNG; rollout then has EndTurn/Strike.
        var sim = new CombatSimulator(StarterData.Create()); var state = new CombatState(42);
        state.CreateCreature(EntityType.Player, 0, 1); state.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(state);
        int pact = state.CreateCard((int)CardId.BurningPact, PileType.Hand);
        int defend = state.CreateCard((int)CardId.Defend, PileType.Hand);
        int strike = state.CreateCard((int)CardId.Strike, PileType.Draw);
        sim.ApplyAction(state, new(ActionType.PlayCard, pact));
        var obs = new CombatObservation(sim, state); var before = state.Clone();
        Assert.Equal(new CombatAction(ActionType.SelectCard, defend), Assert.Single(obs.LegalActions.ToArray()));
        var child = state.Clone(); sim.ApplyAction(child, obs.LegalActions[0]);
        Assert.Equal(new[] { new CombatAction(ActionType.EndTurn), new CombatAction(ActionType.PlayCard, strike, state.EnemyIds[0]) },
            CombatStateAudit.Actions(sim, child));
        var search = new InformationSetMonteCarloTreeSearch(sim);
        int wins = 0, losses = 0;
        for (ulong seed = 0; seed < 256; seed++)
        {
            var rng = new Pcg32(seed, 43);
            bool win = rng.NextInt(weight + 1) != 0;
            var r = search.Search(new(obs, new(1), new HpEvaluator(), seed) { RolloutWeight = weight });
            Assert.Equal(1, r.CompletedIterations);
            Assert.Equal(2L, r.Actions);
            Assert.Equal(win ? 1 : 0, r.Wins);
            Assert.Equal(win ? 1d : -1d, r.MeanFitness!.Value);
            if (win) wins++; else losses++;
        }
        Assert.True(wins > 0 && losses > 0);
        CombatStateAudit.Equal(before, state);
    }

    [Theory]
    [InlineData(EvaluationMode.WorldMean, 1)]
    [InlineData(EvaluationMode.WorldMean, 16)]
    [InlineData(EvaluationMode.Visits, 16)]
    [InlineData(EvaluationMode.InformationVisits, 1)]
    [InlineData(EvaluationMode.InformationVisits, 16)]
    [InlineData(EvaluationMode.InformationMean, 16)]
    public void ActualPolicyReobservesPendingAndKeepsAccounting(EvaluationMode mode, int weight)
    {
        var sim = new CombatSimulator(StarterData.Create()); var state = new CombatState(42);
        state.CreateCreature(EntityType.Player, 0, 1); state.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(state);
        int pact = state.CreateCard((int)CardId.BurningPact, PileType.Hand);
        state.CreateCard((int)CardId.Defend, PileType.Hand);
        state.CreateCard((int)CardId.Strike, PileType.Draw);
        sim.ApplyAction(state, new(ActionType.PlayCard, pact));
        var before = state.Clone();
        int worlds = mode is EvaluationMode.InformationVisits or EvaluationMode.InformationMean ? 1 : 3;
        var runner = new PimcPolicyEvaluation(sim);
        var r = runner.RunRestricted(state, mode, worlds, new(100, MaxActions: 51200), 123, weight);
        Assert.Equal(PolicyOutcome.Victory, r.Outcome); Assert.Equal(1d, r.Fitness!.Value);
        Assert.Equal(2, r.Actions); Assert.Equal(2, r.Searches); Assert.Equal(1, r.PendingSearches);
        Assert.Equal(200L * worlds, r.CompletedIterations);
        Assert.Equal(r.CompletedIterations, r.WinningSamples + r.LosingSamples);
        Assert.Equal(100L * worlds, r.FirstSearchCompleted);
        Assert.True(r.FirstSearchWins > 0);
        Assert.Equal(0, r.SearchesWithoutWinningSample);
        Assert.Equal(0, r.MissingCoverage); Assert.Equal(0L, r.IncompleteIterations);
        if (weight == 1)
        {
            var legacy = runner.Run(state, mode, worlds, 100, 123);
            Assert.Equal(legacy with { Elapsed = TimeSpan.Zero, SearchTime = TimeSpan.Zero },
                r with { Elapsed = TimeSpan.Zero, SearchTime = TimeSpan.Zero });
        }
        CombatStateAudit.Equal(before, state);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidWeightsRejectedBeforeAnySearch(int weight)
    {
        var (sim, state) = Fixture(false); var obs = new CombatObservation(sim, state);
        var p = new PimcRequest(obs, 3, new(0), new HpEvaluator()) { RolloutWeight = weight };
        var i = new InformationSearchRequest(obs, new(0), new HpEvaluator()) { RolloutWeight = weight };
        var search = new InformationSetMonteCarloTreeSearch(sim);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PimcSearch(sim).Search(p));
        Assert.Throws<ArgumentOutOfRangeException>(() => search.Search(i));
        Assert.Throws<ArgumentOutOfRangeException>(() => search.SearchWithDiagnostics(i));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PimcPolicyEvaluation(sim).RunRestricted(state, EvaluationMode.WorldMean, 3, new(0), 123, weight));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(16)]
    public void CooperativeLimitsAndMissingCoverageDoNotInventFitness(int weight)
    {
        var (sim, state) = Fixture(false); var before = state.Clone();
        var obs = new CombatObservation(sim, state);
        var p = new PimcRequest(obs, 3, new(100), new HpEvaluator(), Aggregation: PimcAggregation.WorldMean)
            { RolloutWeight = weight };
        var pimc = new PimcSearch(sim);
        var zero = pimc.Search(p with { TotalTimeLimit = TimeSpan.Zero });
        Assert.True(zero.TotalTimeExpired); Assert.False(zero.Cancelled);
        Assert.Equal(0, zero.WorldsSearched); Assert.Equal(0L, zero.CompletedIterations);
        Assert.Null(zero.Recommendation);
        Assert.All(zero.RootActions, a => { Assert.Equal(0, a.SampledWorlds); Assert.Null(a.MeanFitness); });
        Assert.Throws<ArgumentOutOfRangeException>(() => pimc.Search(p with { TotalTimeLimit = TimeSpan.FromTicks(-1) }));
        var insufficient = pimc.Search(p with { Limits = new(1) });
        Assert.Null(insufficient.Recommendation); Assert.Equal(3L, insufficient.CompletedIterations);
        var capped = pimc.Search(p with { Limits = new(100, MaxActions: 0), TotalTimeLimit = TimeSpan.FromMinutes(1) });
        Assert.Equal(3, capped.WorldsSearched); Assert.Equal(0L, capped.CompletedIterations); Assert.Null(capped.Recommendation);
        var cancelled = pimc.Search(p, new CancellationToken(true));
        Assert.True(cancelled.Cancelled); Assert.Equal(0, cancelled.WorldsSearched); Assert.Null(cancelled.Recommendation);
        var info = new InformationSetMonteCarloTreeSearch(sim);
        var i = new InformationSearchRequest(obs, new(100, MaxTrajectoryActions: 1), new HpEvaluator()) { RolloutWeight = weight };
        // Any single legal action in this 80HP/30HP fixture leaves combat ongoing.
        var limited = info.Search(i);
        Assert.Equal(1, limited.IncompleteIterations); Assert.Equal(0, limited.CompletedIterations); Assert.Null(limited.Recommendation);
        Assert.All(limited.RootActions, a => Assert.Null(a.MeanFitness));
        var timed = info.Search(i with { Limits = new(100, TimeLimit: TimeSpan.Zero) });
        Assert.Equal(MctsStopReason.TimeLimit, timed.StopReason); Assert.Null(timed.Recommendation);
        var policy = new PimcPolicyEvaluation(sim).RunRestricted(state, EvaluationMode.WorldMean, 3, new(100),
            123, weight, TimeSpan.Zero);
        Assert.Equal(PolicyOutcome.MissingRecommendation, policy.Outcome); Assert.Null(policy.Fitness);
        Assert.Equal(1, policy.MissingCoverage); Assert.Equal(1, policy.SearchesWithoutWinningSample);
        CombatStateAudit.Equal(before, state);
    }

    private static void Equal(PimcResult a, PimcResult b)
    {
        Assert.Equal(a.RootActions, b.RootActions);
        Assert.Equal(a with { RootActions = b.RootActions, Elapsed = TimeSpan.Zero }, b with { Elapsed = TimeSpan.Zero });
    }
    private static void Equal(MctsResult a, MctsResult b)
    {
        Assert.Equal(a.RootActions, b.RootActions);
        Assert.Equal(a.BestPath, b.BestPath);
        Assert.Equal(a with { RootActions = b.RootActions, BestPath = b.BestPath, Elapsed = TimeSpan.Zero }, b with { Elapsed = TimeSpan.Zero });
    }
}
