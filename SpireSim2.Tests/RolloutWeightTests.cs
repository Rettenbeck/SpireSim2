using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class RolloutWeightTests
{
    // Deliberately nonfirst EndTurn and multiple legal targets.
    private static readonly CombatAction[] Choice =
    [
        new(ActionType.PlayCard, 6, 1),
        new(ActionType.EndTurn),
        new(ActionType.PlayCard, 6, 2),
        new(ActionType.PlayCard, 7)
    ];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void IntegerTicketsAndDistributionMatchIndependentMapping(int weight)
    {
        const int samples = 16384;
        var tickets = weight == 1 ? Choice :
            new[] { Choice[1] }.Concat(new[] { Choice[0], Choice[2], Choice[3] }
                .SelectMany(a => Enumerable.Repeat(a, weight))).ToArray();
        var rng = new Pcg32(19, 17); var expected = rng;
        var counts = new int[Choice.Length];
        for (int i = 0; i < samples; i++)
        {
            int index = RolloutActionSelection.Select(Choice, RolloutStrategy.Weighted, ref rng, weight);
            Assert.Equal(tickets[expected.NextInt(tickets.Length)], Choice[index]);
            counts[index]++;
        }
        Assert.Equal(expected.NextUInt(), rng.NextUInt());
        double end = 1.0 / (1 + 3 * weight);
        double other = weight * end;
        Assert.InRange((double)counts[1] / samples, end - 0.02, end + 0.02);
        foreach (int i in new[] { 0, 2, 3 })
            Assert.InRange((double)counts[i] / samples, other - 0.025, other + 0.025);
        Assert.All(counts, n => Assert.True(n > 0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void ForcedAndPendingChoicesRetainExactUniformRng(int weight)
    {
        CombatAction[][] cases =
        [
            [new(ActionType.SelectCard, 10), new(ActionType.FinishSelection), new(ActionType.SelectCard, 11)],
            [new(ActionType.EndTurn)],
            [new(ActionType.SelectCard, 10)],
            [new(ActionType.PlayCard, 12, 1)]
        ];
        foreach (var actions in cases)
        {
            var rng = new Pcg32(42, 17); var expected = rng;
            for (int i = 0; i < 128; i++)
                Assert.Equal(expected.NextInt(actions.Length),
                    RolloutActionSelection.Select(actions, RolloutStrategy.Weighted, ref rng, weight));
            Assert.Equal(expected.NextUInt(), rng.NextUInt());
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void ActualOneActionRolloutUsesRequestedWeight(int weight)
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1);
        int enemy = root.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(root); int card = root.CreateCard((int)CardId.Strike, PileType.Hand);
        var before = root.Clone();
        var end = new CombatAction(ActionType.EndTurn);
        var strike = new CombatAction(ActionType.PlayCard, card, enemy);
        Assert.Equal(new[] { end, strike }, CombatStateAudit.Actions(sim, root));
        var rollout = new RandomRollout(sim, weight); var eval = new HpEvaluator();
        int wins = 0, losses = 0;
        var trace = new List<CombatAction>();
        for (ulong seed = 0; seed < 512; seed++)
        {
            var rng = new Pcg32(seed, 17); var expected = rng;
            bool chooseEnd = expected.NextInt(1 + weight) == 0;
            trace.Clear();
            var r = rollout.Run(root, eval, 1, ref rng, 1, trace: trace);
            Assert.Equal(chooseEnd ? end : strike, Assert.Single(trace));
            Assert.Equal(1, r.Actions);
            Assert.Equal(chooseEnd ? RolloutStatus.Defeat : RolloutStatus.Victory, r.Status);
            Assert.Equal(chooseEnd ? -1d : 1d, r.Fitness!.Value);
            Assert.Equal(expected.NextUInt(), rng.NextUInt());
            if (chooseEnd) losses++; else wins++;
        }
        Assert.True(wins > 0 && losses > 0);
        CombatStateAudit.Equal(before, root);
    }

    private static (CombatSimulator sim, CombatState root) Setup(bool pending)
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 30);
        root.CreateCreature(EntityType.Enemy, 0, 24);
        int pact = -1;
        foreach (var id in new[] { CardId.Strike, CardId.Strike, CardId.Defend, CardId.Bash,
            CardId.ShrugItOff, CardId.BurningPact, CardId.Defend, CardId.Strike })
        {
            int card = root.CreateCard((int)id, PileType.Draw);
            if (id == CardId.BurningPact) pact = card;
        }
        root.ShuffleDrawPile();
        if (pending)
        {
            root.MoveCard(pact, PileType.None);
            root.MoveCard(pact, PileType.Draw);
        }
        sim.StartCombat(root);
        if (pending)
        {
            sim.ApplyAction(root, new(ActionType.PlayCard, pact));
            Assert.Equal(DecisionType.SelectCard, root.PendingDecision.Type);
        }
        return (sim, root);
    }

    [Theory]
    [InlineData(1, false, false)]
    [InlineData(1, false, true)]
    [InlineData(1, true, false)]
    [InlineData(1, true, true)]
    [InlineData(4, false, false)]
    [InlineData(4, false, true)]
    [InlineData(4, true, false)]
    [InlineData(4, true, true)]
    public void ReferenceWeightsMatchLegacyRolloutAndMctsExactly(int weight, bool pending, bool randomTies)
    {
        var (sim, root) = Setup(pending); var before = root.Clone();
        var eval = new HpEvaluator(); var search = new MonteCarloTreeSearch(sim);
        var legacy = weight == 1 ? RolloutStrategy.Uniform : RolloutStrategy.Weighted;
        var a = new RandomRollout(sim, legacy); var b = new RandomRollout(sim, weight);
        for (ulong seed = 0; seed < 8; seed++)
        {
            var ar = new Pcg32(seed, 17); var br = ar;
            var at = new List<CombatAction>(); var bt = new List<CombatAction>();
            Assert.Equal(a.Run(root, eval, 30, ref ar, trace: at), b.Run(root, eval, 30, ref br, trace: bt));
            Assert.Equal(at.ToArray(), bt.ToArray());
            Assert.Equal(ar.NextUInt(), br.NextUInt());
        }
        var req = new MctsRequest(root, new(600), eval, 19, CaptureBest: true, RandomTies: randomTies);
        var reference = weight == 1 ? search.Search(req) : search.SearchWithRolloutStrategy(req, legacy);
        EqualResult(reference, search.SearchWithRolloutWeight(req, weight));
        CombatStateAudit.Equal(before, root);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(8, false)]
    [InlineData(8, true)]
    [InlineData(16, false)]
    [InlineData(16, true)]
    public void NewWeightsAreDeterministicWithReplayableWitness(int weight, bool pending)
    {
        var (sim, root) = Setup(pending); var before = root.Clone();
        var search = new MonteCarloTreeSearch(sim);
        var req = new MctsRequest(root, new(600), new HpEvaluator(), 123, CaptureBest: true);
        var r = search.SearchWithRolloutWeight(req, weight);
        EqualResult(r, search.SearchWithRolloutWeight(req, weight));
        Assert.Equal(600, r.CompletedIterations);
        Assert.Equal(0, r.IncompleteIterations);
        Assert.Equal(r.CompletedIterations, r.Wins + r.Losses);
        Assert.Equal(r.CompletedIterations, r.RootActions.Sum(x => x.Visits));
        Assert.Equal(CombatStateAudit.Actions(sim, root), r.RootActions.Select(x => x.Action).ToArray());
        Assert.True(sim.IsLegal(root, r.Recommendation!.Value));
        var copy = root.Clone();
        foreach (var action in r.BestPath)
        {
            Assert.True(sim.IsLegal(copy, action)); sim.ApplyAction(copy, action);
        }
        Assert.NotEqual(CombatOutcome.Ongoing, copy.Outcome);
        Assert.Equal(req.Evaluator.Evaluate(copy, 30), r.BestFitness!.Value);
        CombatStateAudit.Equal(before, root);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void NonpositiveWeightRejectedEvenAtZeroBudget(int weight)
    {
        var (sim, root) = Setup(false);
        Assert.Throws<ArgumentOutOfRangeException>(() => new RandomRollout(sim, weight));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MonteCarloTreeSearch(sim)
            .SearchWithRolloutWeight(new(root, new(0), new HpEvaluator()), weight));
    }

    [Fact]
    public void OversizeTicketBoundDoesNotWrapOrConsumeRng()
    {
        var rng = new Pcg32(19, 17); var expected = rng;
        Assert.Throws<OverflowException>(() =>
            RolloutActionSelection.Select(Choice, RolloutStrategy.Weighted, ref rng, int.MaxValue));
        Assert.Equal(expected.NextUInt(), rng.NextUInt());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(16)]
    public void LimitsAndCancellationDoNotInventFitnessOrConsumeRng(int weight)
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 20); root.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(root);
        var before = root.Clone();
        var eval = new HpEvaluator(); var rollout = new RandomRollout(sim, weight);
        var rng = new Pcg32(42, 17); var expected = rng;
        var limited = rollout.Run(root, eval, 20, ref rng, 0);
        Assert.Equal(RolloutStatus.ActionLimit, limited.Status); Assert.Null(limited.Fitness);
        var cancelled = rollout.Run(root, eval, 20, ref rng, cancellationToken: new CancellationToken(true));
        Assert.Equal(RolloutStatus.Cancelled, cancelled.Status); Assert.Null(cancelled.Fitness);
        Assert.Equal(0, limited.Actions + cancelled.Actions);
        Assert.Equal(expected.NextUInt(), rng.NextUInt());
        var search = new MonteCarloTreeSearch(sim);
        var req = new MctsRequest(root, new(600), eval, CaptureBest: true);
        foreach (var limit in new[] { new MctsLimits(600, MaxTrajectoryActions: 1), new MctsLimits(600, MaxActions: 1) })
        {
            var r = search.SearchWithRolloutWeight(req with { Limits = limit }, weight);
            Assert.Equal(0, r.CompletedIterations);
            Assert.Equal(1, r.IncompleteIterations);
            Assert.Equal(1L, r.Actions);
            Assert.Equal(0, Assert.Single(r.RootActions).Visits);
            Assert.Null(r.BestFitness); Assert.Null(r.Recommendation);
        }
        Assert.Equal(MctsStopReason.Cancelled,
            search.SearchWithRolloutWeight(req, weight, new CancellationToken(true)).StopReason);
        Assert.Equal(MctsStopReason.TimeLimit,
            search.SearchWithRolloutWeight(req with { Limits = new(600, TimeLimit: TimeSpan.Zero) }, weight).StopReason);
        CombatStateAudit.Equal(before, root);
    }

    private static void EqualResult(MctsResult a, MctsResult b)
    {
        Assert.Equal(a.Recommendation, b.Recommendation); Assert.Equal(a.MeanFitness, b.MeanFitness);
        Assert.Equal(a.RootActions, b.RootActions); Assert.Equal(a.BestPath, b.BestPath);
        Assert.Equal(a.BestFitness, b.BestFitness); Assert.Equal(a.CompletedIterations, b.CompletedIterations);
        Assert.Equal(a.IncompleteIterations, b.IncompleteIterations); Assert.Equal(a.Actions, b.Actions);
        Assert.Equal(a.Nodes, b.Nodes); Assert.Equal(a.Wins, b.Wins); Assert.Equal(a.Losses, b.Losses);
        Assert.Equal(a.StopReason, b.StopReason);
    }
}
