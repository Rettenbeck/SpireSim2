using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class RolloutStrategyTests
{
    // Deliberately not the simulator's EndTurn-first order: the weighted
    // selector must address the actual legal-action index, not its position.
    private static readonly CombatAction[] Choice =
    [
        new(ActionType.PlayCard, 6, 1),
        new(ActionType.EndTurn),
        new(ActionType.PlayCard, 6, 2),
        new(ActionType.PlayCard, 7)
    ];

    [Theory]
    [InlineData(RolloutStrategy.Uniform, 0.25)]
    [InlineData(RolloutStrategy.Weighted, 1.0 / 13)]
    [InlineData(RolloutStrategy.Mixed, 0.5 * (0.25 + 1.0 / 13))]
    public void ExpectedDistributionKeepsEveryActionPossible(RolloutStrategy strategy, double endProbability)
    {
        const int samples = 16384;
        var rng = new Pcg32(19, 17);
        var counts = new int[Choice.Length];
        for (int i = 0; i < samples; i++)
            counts[RolloutActionSelection.Select(Choice, strategy, ref rng)]++;
        Assert.InRange((double)counts[1] / samples, endProbability - 0.025, endProbability + 0.025);
        double other = (1 - endProbability) / 3;
        foreach (int i in new[] { 0, 2, 3 })
            Assert.InRange((double)counts[i] / samples, other - 0.025, other + 0.025);
    }

    [Theory]
    [InlineData(RolloutStrategy.Uniform)]
    [InlineData(RolloutStrategy.Weighted)]
    [InlineData(RolloutStrategy.Mixed)]
    public void ExactWeightedTicketMappingAndRng(RolloutStrategy strategy)
    {
        // Independent, straightforward ticket table: four copies of each
        // alternative in order, EndTurn once at the front of the ticket table.
        CombatAction[] tickets = [Choice[1], Choice[0], Choice[0], Choice[0], Choice[0],
            Choice[2], Choice[2], Choice[2], Choice[2], Choice[3], Choice[3], Choice[3], Choice[3]];
        var actual = new Pcg32(123, 17); var expected = actual;
        for (int i = 0; i < 1024; i++)
        {
            bool uniform = strategy == RolloutStrategy.Uniform ||
                (strategy == RolloutStrategy.Mixed && expected.NextInt(2) == 0);
            var expectedAction = uniform ? Choice[expected.NextInt(Choice.Length)] : tickets[expected.NextInt(tickets.Length)];
            Assert.Equal(expectedAction, Choice[RolloutActionSelection.Select(Choice, strategy, ref actual)]);
        }
        Assert.Equal(expected.NextUInt(), actual.NextUInt());
    }

    [Theory]
    [InlineData(RolloutStrategy.Weighted)]
    [InlineData(RolloutStrategy.Mixed)]
    public void NoEndTurnOrForcedActionPreservesUniformRng(RolloutStrategy strategy)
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
                Assert.Equal(expected.NextInt(actions.Length), RolloutActionSelection.Select(actions, strategy, ref rng));
            Assert.Equal(expected.NextUInt(), rng.NextUInt());
        }
    }

    [Theory]
    [InlineData(RolloutStrategy.Weighted)]
    [InlineData(RolloutStrategy.Mixed)]
    public void ActualRolloutSamplesWeightedActionsAndConsumesExpectedRng(RolloutStrategy strategy)
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1);
        int enemy = root.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(root); int card = root.CreateCard((int)CardId.Strike, PileType.Hand);
        var before = root.Clone();
        var end = new CombatAction(ActionType.EndTurn);
        var strike = new CombatAction(ActionType.PlayCard, card, enemy);
        Assert.Equal(new[] { end, strike }, CombatStateAudit.Actions(sim, root));
        var rollout = new RandomRollout(sim, strategy);
        var eval = new HpEvaluator();
        int wins = 0, losses = 0;
        for (ulong seed = 0; seed < 128; seed++)
        {
            var rng = new Pcg32(seed, 17); var expected = rng;
            bool uniform = strategy == RolloutStrategy.Mixed && expected.NextInt(2) == 0;
            bool chooseEnd = expected.NextInt(uniform ? 2 : 5) == 0;
            var trace = new List<CombatAction>();
            var r = rollout.Run(root, eval, 1, ref rng, 1, trace: trace);
            Assert.Equal(chooseEnd ? end : strike, Assert.Single(trace));
            Assert.Equal(1, r.Actions);
            Assert.Equal(chooseEnd ? RolloutStatus.Defeat : RolloutStatus.Victory, r.Status);
            Assert.Equal(chooseEnd ? -1d : 1d, r.Fitness!.Value);
            Assert.Equal(expected.NextUInt(), rng.NextUInt());
            if (chooseEnd) losses++; else wins++;
            CombatStateAudit.Equal(before, root);
        }
        Assert.True(wins > 0 && losses > 0);
    }

    private static (CombatSimulator sim, CombatState root) Setup(bool pending = false)
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 30);
        root.CreateCreature(EntityType.Enemy, 0, 24);
        foreach (var id in new[] { CardId.Strike, CardId.Strike, CardId.Defend, CardId.Bash,
            CardId.ShrugItOff, CardId.BurningPact, CardId.Defend, CardId.Strike })
            root.CreateCard((int)id, PileType.Draw);
        if (pending)
        {
            int pact = -1;
            foreach (int id in root.Pile(PileType.Draw))
                if (root.GetEntity(id).DefinitionId == (int)CardId.BurningPact) pact = id;
            root.MoveCard(pact, PileType.None);
            root.MoveCard(pact, PileType.Draw);
            sim.StartCombat(root);
            sim.ApplyAction(root, new(ActionType.PlayCard, pact));
            Assert.Equal(DecisionType.SelectCard, root.PendingDecision.Type);
        }
        else { root.ShuffleDrawPile(); sim.StartCombat(root); }
        return (sim, root);
    }

    [Theory]
    [InlineData(RolloutStrategy.Uniform, false)]
    [InlineData(RolloutStrategy.Uniform, true)]
    [InlineData(RolloutStrategy.Weighted, false)]
    [InlineData(RolloutStrategy.Weighted, true)]
    [InlineData(RolloutStrategy.Mixed, false)]
    [InlineData(RolloutStrategy.Mixed, true)]
    public void RolloutTraceReplaysAndWorkspaceCanBeReused(RolloutStrategy strategy, bool pending)
    {
        var (sim, root) = Setup(pending); var before = root.Clone();
        var eval = new HpEvaluator(); var rollout = new RandomRollout(sim, strategy);
        for (ulong seed = 0; seed < 8; seed++)
        {
            var a = new Pcg32(seed, 17); var b = a;
            var trace = new List<CombatAction>(); var repeated = new List<CombatAction>();
            // Exercise both early cutoffs and full trajectories.
            int cap = seed == 0 ? 1 : 128;
            var r = rollout.Run(root, eval, 30, ref a, cap, trace: trace);
            var again = rollout.Run(root, eval, 30, ref b, cap, trace: repeated);
            Assert.Equal(r, again);
            Assert.Equal(trace.ToArray(), repeated.ToArray());
            Assert.Equal(a.NextUInt(), b.NextUInt());
            Assert.Equal(r.Actions, trace.Count);
            Assert.InRange(r.Actions, 0, cap);
            var copy = root.Clone();
            foreach (var action in trace)
            {
                Assert.True(sim.IsLegal(copy, action)); sim.ApplyAction(copy, action);
            }
            Assert.Equal(copy.Creature(copy.PlayerId).Hp, r.RemainingHp);
            Assert.Equal(copy.Turn - root.Turn, r.Turns);
            Assert.Equal(copy.Outcome switch {
                CombatOutcome.Victory => RolloutStatus.Victory,
                CombatOutcome.Defeat => RolloutStatus.Defeat,
                _ => RolloutStatus.ActionLimit
            }, r.Status);
            Assert.Equal(copy.Outcome == CombatOutcome.Ongoing ? (double?)null : eval.Evaluate(copy, 30), r.Fitness);
            CombatStateAudit.Equal(before, root);
        }
    }

    [Theory]
    [InlineData(RolloutStrategy.Weighted)]
    [InlineData(RolloutStrategy.Mixed)]
    public void WideBufferAndSmallerPendingRootUseOnlyCurrentLegalActions(RolloutStrategy strategy)
    {
        var (sim, pending) = Setup(true);
        var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < 40; i++) root.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(root);
        root.CreateCard((int)CardId.Strike, PileType.Hand);
        var before = root.Clone();
        var actions = CombatStateAudit.Actions(sim, root);
        Assert.Equal(41, actions.Length);
        ulong seed = 0; int index;
        do {
            var probe = new Pcg32(seed++, 17);
            index = RolloutActionSelection.Select(actions, strategy, ref probe);
        } while (index < 32);
        var rollout = new RandomRollout(sim, strategy); var rng = new Pcg32(seed - 1, 17);
        var trace = new List<CombatAction>();
        var result = rollout.Run(root, new HpEvaluator(), 80, ref rng, 1, trace: trace);
        Assert.Equal(actions[index], Assert.Single(trace));
        Assert.Equal(1, result.Actions);
        CombatStateAudit.Equal(before, root);

        var snapshot = pending.Clone();
        var a = new Pcg32(77, 17); var b = a;
        trace.Clear(); var expectedTrace = new List<CombatAction>();
        // Real pending decision: all strategies have identical choice/RNG
        // for its first action, even after reusing a larger workspace.
        var expected = new RandomRollout(sim).Run(pending, new HpEvaluator(), 30, ref b, 1, trace: expectedTrace);
        var actual = rollout.Run(pending, new HpEvaluator(), 30, ref a, 1, trace: trace);
        Assert.Equal(expected, actual);
        Assert.Equal(Assert.Single(expectedTrace), Assert.Single(trace));
        Assert.Equal(b.NextUInt(), a.NextUInt());
        CombatStateAudit.Equal(snapshot, pending);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExplicitUniformMatchesDefaultExactly(bool pending, bool randomTies)
    {
        var (sim, root) = Setup(pending); var before = root.Clone();
        var search = new MonteCarloTreeSearch(sim);
        var req = new MctsRequest(root, new(600), new HpEvaluator(), 19, CaptureBest: true, RandomTies: randomTies);
        EqualResult(search.Search(req), search.SearchWithRolloutStrategy(req, RolloutStrategy.Uniform));
        CombatStateAudit.Equal(before, root);
    }

    [Theory]
    [InlineData(RolloutStrategy.Weighted, false)]
    [InlineData(RolloutStrategy.Weighted, true)]
    [InlineData(RolloutStrategy.Mixed, false)]
    [InlineData(RolloutStrategy.Mixed, true)]
    public void WeightedMctsIsDeterministicAndReplaysBestPath(RolloutStrategy strategy, bool pending)
    {
        var (sim, root) = Setup(pending); var before = root.Clone();
        var search = new MonteCarloTreeSearch(sim);
        var req = new MctsRequest(root, new(600), new HpEvaluator(), 19, CaptureBest: true);
        var r = search.SearchWithRolloutStrategy(req, strategy);
        EqualResult(r, search.SearchWithRolloutStrategy(req, strategy));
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
    [InlineData(RolloutStrategy.Weighted)]
    [InlineData(RolloutStrategy.Mixed)]
    public void LimitsCancellationAndTerminalRewardAreUnchanged(RolloutStrategy strategy)
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 20); root.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(root);
        var eval = new HpEvaluator(); var rollout = new RandomRollout(sim, strategy);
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
            var r = search.SearchWithRolloutStrategy(req with { Limits = limit }, strategy);
            Assert.Equal(0, r.CompletedIterations);
            Assert.Equal(1, r.IncompleteIterations);
            Assert.Equal(1L, r.Actions);
            Assert.Equal(0, Assert.Single(r.RootActions).Visits);
            Assert.Null(r.BestFitness); Assert.Null(r.Recommendation);
        }
        Assert.Equal(MctsStopReason.Cancelled,
            search.SearchWithRolloutStrategy(req, strategy, new CancellationToken(true)).StopReason);
        Assert.Equal(MctsStopReason.TimeLimit,
            search.SearchWithRolloutStrategy(req with { Limits = new(600, TimeLimit: TimeSpan.Zero) }, strategy).StopReason);
        // Terminal root still returns terminal reward even at zero budget.
        // Set up an easy actual victory; do not fabricate terminal state.
        var win = new CombatState(42); win.CreateCreature(EntityType.Player, 0, 1);
        int enemy = win.CreateCreature(EntityType.Enemy, 0, 6); sim.StartCombat(win);
        int card = win.CreateCard((int)CardId.Strike, PileType.Hand);
        sim.ApplyAction(win, new(ActionType.PlayCard, card, enemy));
        var terminal = search.SearchWithRolloutStrategy(new(win, new(0), eval, CaptureBest: true), strategy);
        Assert.Equal(MctsStopReason.TerminalRoot, terminal.StopReason);
        Assert.Equal(1d, terminal.BestFitness!.Value); Assert.Null(terminal.Recommendation);
        var rolloutWin = rollout.Run(win, eval, 1, ref rng, 0);
        Assert.Equal(RolloutStatus.Victory, rolloutWin.Status); Assert.Equal(1d, rolloutWin.Fitness!.Value);
        Assert.Equal(0, rolloutWin.Actions);
    }

    [Fact]
    public void InvalidStrategyIsRejectedEvenWithZeroIterations()
    {
        var (sim, root) = Setup();
        Assert.Throws<ArgumentOutOfRangeException>(() => new RandomRollout(sim, (RolloutStrategy)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MonteCarloTreeSearch(sim)
            .SearchWithRolloutStrategy(new(root, new(0), new HpEvaluator()), (RolloutStrategy)99));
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
