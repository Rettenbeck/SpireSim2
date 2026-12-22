using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using SpireSim2.Workbench;
using Xunit;

public class CombatStatisticsTests
{
    private static CombatSession Lab(CardId[] deck, int enemyHp = 100, int enemies = 1,
        int enemyBlock = 0, int hp = 80, ScenarioBuff[]? buffs = null, int? energy = null, int? block = null)
    {
        var session = new CombatSession();
        session.Load(ScenarioCatalog.CreateEditable(ScenarioId.Starter, 42) with
        {
            Name = "Statistics lab", ShuffleDeck = false,
            Deck = deck.Select(id => new ScenarioCard(id)).ToArray(),
            Player = new(hp, hp, OpeningEnergy: energy, OpeningBlock: block),
            Enemies = Enumerable.Range(0, enemies).Select(_ => new ScenarioEnemy(enemyHp, enemyHp, Block: enemyBlock)).ToArray(),
            StartingBuffs = buffs ?? []
        });
        return session;
    }

    private static void Play(CombatSession session, CardId card)
    {
        var view = session.GetView();
        var id = view.Hand.First(c => c.Name == DisplayNames.Card(card) || c.Name == DisplayNames.Card(card) + "+").Id;
        Assert.True(session.TryApply(view.Actions.First(a => a.Action.Type == ActionType.PlayCard && a.Action.CardId == id).Action));
    }

    private static CombatCardCounters Card(CombatStatisticsView view, CardId card, bool upgraded = false) =>
        view.ByDefinition.Single(r => r.Definition == card && r.Upgraded == upgraded).Counts;

    private static void Reconciled(CombatStatisticsView view)
    {
        Assert.Equal(0L, view.EnergyBalanceDifference);
        Assert.Equal(0L, view.BlockBalanceDifference);
        Assert.Equal(view.Total.Damage, view.Total.EnemyHp + view.Total.EnemyBlock + view.Total.Overkill);
    }

    private static void Equal(CombatState a, CombatState b)
    {
        CombatStateAudit.Equal(a, b);
        Assert.Equal(new ExactStateKeyBuffer().CreateProbe(a).Freeze(), new ExactStateKeyBuffer().CreateProbe(b).Freeze());
    }

    private static void EqualStats(CombatStatisticsView a, CombatStatisticsView b)
    {
        Assert.Equal(a.ByDefinition.ToArray(), b.ByDefinition.ToArray());
        Assert.Equal(a.ByInstance.ToArray(), b.ByInstance.ToArray());
        Assert.Equal(a with { ByDefinition = b.ByDefinition, ByInstance = b.ByInstance }, b);
    }

    private sealed class Sink : ICombatMetricSink
    {
        public readonly List<CombatMetric> Events = new();
        public void Record(in CombatMetric metric) => Events.Add(metric);
    }

    [Theory]
    [InlineData(ScenarioId.Starter)]
    [InlineData(ScenarioId.A)]
    [InlineData(ScenarioId.B)]
    [InlineData(ScenarioId.C)]
    [InlineData(ScenarioId.D)]
    [InlineData(ScenarioId.DPending)]
    public void RecordingAndDisabledPathsHaveExactIdenticalStateAcrossDecisions(ScenarioId scenario)
    {
        var data = StarterData.Create();
        var sink = new Sink();
        var normal = new CombatSimulator(data);
        var recorded = new CombatSimulator(data, sink);
        var a = ScenarioCatalog.CreateStarted(normal, scenario, 50);
        var b = ScenarioCatalog.CreateStarted(recorded, scenario, 50);
        Equal(a, b);
        Assert.Equal(5, sink.Events.Count(m => m.Kind == CombatMetricKind.CardDrawn));
        for (int i = 0; i < 30 && a.Outcome == CombatOutcome.Ongoing; i++)
        {
            var legal = CombatStateAudit.Actions(normal, a);
            Assert.Equal(legal, CombatStateAudit.Actions(recorded, b));
            normal.ApplyAction(a, legal[i % legal.Length]);
            recorded.ApplyAction(b, legal[i % legal.Length]);
            Equal(a, b);
        }
        Assert.NotEmpty(sink.Events);
    }

    [Fact]
    public void OpeningIncludesDrawsAndUndrawnDeckCardsAndResetRestoresOpening()
    {
        var session = Lab([CardId.Bash, CardId.Strike, CardId.Strike, CardId.Defend, CardId.Defend, CardId.Defend]);
        var opening = session.GetStatistics();
        Assert.True(opening.FromCombatStart);
        Assert.Equal(0, opening.OriginTurn);
        Assert.Equal(0L, opening.RecordedDecisions);
        Assert.Equal(5L, opening.Total.Drawn);
        Assert.Equal(3L, opening.EnergyGranted);
        Assert.Equal(6, opening.ByInstance.Count);
        Assert.Equal(0L, Card(opening, CardId.Bash).Drawn);
        Assert.Null(Card(opening, CardId.Bash).ExecutionsPerDraw);
        Assert.Equal(2L, Card(opening, CardId.Strike).Drawn);
        Reconciled(opening);
        Play(session, CardId.Strike);
        session.Reset();
        EqualStats(opening, session.GetStatistics());
    }

    [Fact]
    public void InnateAndReactionDrawPathsCountActualDraws()
    {
        var session = new CombatSession();
        session.Load(ScenarioCatalog.CreateEditable(ScenarioId.Starter, 42) with
        {
            ShuffleDeck = false, Deck = [new(CardId.Juggling, true), new(CardId.Defend), new(CardId.Defend),
                new(CardId.Defend), new(CardId.Defend), new(CardId.Strike)],
            Enemies = [new(100, 100)], StartingBuffs = [new(BuffId.Hellraiser, 1)]
        });
        var v = session.GetStatistics();
        Assert.Equal(5L, v.Total.Drawn);
        Assert.Equal(1L, Card(v, CardId.Juggling, true).Drawn);
        Assert.Equal(1L, Card(v, CardId.Strike).Drawn);
        Assert.Equal(1L, Card(v, CardId.Strike).AutoPlayed);
        Assert.Equal(1L, Card(v, CardId.Strike).Executions);
        Assert.Equal(0L, Card(v, CardId.Strike).EnergySpent);
        Reconciled(v);
    }

    [Theory]
    [InlineData(20, 3, 3, 3, 0)]
    [InlineData(2, 1, 1, 2, 3)]
    [InlineData(20, 10, 6, 0, 0)]
    public void ActualDamageSeparatesEnemyBlockHpAndOverkill(int hp, int startBlock, int blocked, int lost, int overkill)
    {
        var session = Lab([CardId.Strike], hp, enemyBlock: startBlock);
        Play(session, CardId.Strike);
        var v = session.GetStatistics();
        Assert.Equal(6L, v.Total.Damage);
        Assert.Equal((long)blocked, v.Total.EnemyBlock);
        Assert.Equal((long)lost, v.Total.EnemyHp);
        Assert.Equal((long)overkill, v.Total.Overkill);
        Assert.Equal(v.Total, Card(v, CardId.Strike));
        Assert.Equal(1L, v.Total.Executions);
        Assert.Equal(1L, v.Total.EnergySpent);
        Assert.Equal(1d, v.Total.ExecutionsPerDraw);
        Reconciled(v);
    }

    [Theory]
    [InlineData(false, 24, 0)]
    [InlineData(true, 0, 24)]
    public void BlockAbsorptionResetAndBarricadeConserveActualBlock(bool barricade, int expired, int remaining)
    {
        var session = Lab([CardId.Impervious], buffs: barricade ? [new(BuffId.Barricade, 1)] : []);
        Play(session, CardId.Impervious);
        Assert.Equal(30L, session.GetStatistics().Total.BlockGained);
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var v = session.GetStatistics();
        Assert.Equal(6L, v.IncomingDamage);
        Assert.Equal(6L, v.BlockAbsorbed);
        Assert.Equal(0L, v.IncomingHpLost);
        Assert.Equal((long)expired, v.BlockExpired);
        Assert.Equal(remaining, v.RemainingBlock);
        Assert.Equal(0.2, v.BlockUseFraction);
        Assert.Equal(30L, Card(v, CardId.Impervious).BlockGained);
        Reconciled(v);
    }

    [Fact]
    public void EnergyGrantsCostsExpiredAndSelfHpLoss()
    {
        var session = Lab([CardId.BloodLetting, CardId.Strike]);
        Play(session, CardId.BloodLetting);
        Play(session, CardId.Strike);
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var v = session.GetStatistics();
        Assert.Equal(8L, v.EnergyGranted);
        Assert.Equal(1L, v.Total.EnergySpent);
        Assert.Equal(4L, v.EnergyExpired);
        Assert.Equal(3, v.RemainingEnergy);
        Assert.Equal(3L, v.OtherHpLost);
        Assert.Equal(6L, v.IncomingHpLost);
        Assert.Equal(0L, Card(v, CardId.BloodLetting).EnergySpent);
        Assert.Equal(1L, Card(v, CardId.Strike).EnergySpent);
        Assert.Equal(1L, v.Reshuffles);
        Assert.Equal(4L, v.Total.Drawn);
        Reconciled(v);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 4)]
    [InlineData(5, 12)]
    public void OpeningOverridesAreSeparateFromGains(int energy, int block)
    {
        var session = Lab([CardId.Defend], energy: energy, block: block);
        var v = session.GetStatistics();
        Assert.Equal(3L, v.EnergyGranted);
        Assert.Equal((long)energy - 3, v.OpeningEnergyAdjustment);
        Assert.Equal((long)block, v.OpeningBlockAdjustment);
        Assert.Equal(0L, v.Total.BlockGained);
        Assert.Equal((long)energy, v.EnergyAvailable);
        Assert.Equal((long)block, v.BlockAvailable);
        Reconciled(v);
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        Reconciled(session.GetStatistics());
    }

    [Fact]
    public void XCostAreaMultiHitCountsOneExecutionAndActualEnergy()
    {
        var session = Lab([CardId.Whirlwind], enemies: 2);
        Play(session, CardId.Whirlwind);
        var v = session.GetStatistics();
        Assert.Equal(30L, v.Total.Damage);
        Assert.Equal(30L, v.Total.EnemyHp);
        Assert.Equal(3L, v.Total.EnergySpent);
        Assert.Equal(1L, v.Total.Executions);
        Assert.Equal(0, v.RemainingEnergy);
        Reconciled(v);
    }

    [Fact]
    public void ReplayExecutionsNotExtraPaidPlays()
    {
        var session = Lab([CardId.OneTwoPunch, CardId.Strike]);
        Play(session, CardId.OneTwoPunch);
        Play(session, CardId.Strike);
        var v = session.GetStatistics();
        var strike = Card(v, CardId.Strike);
        Assert.Equal(1L, strike.Chosen);
        Assert.Equal(0L, strike.AutoPlayed);
        Assert.Equal(2L, strike.Executions);
        Assert.Equal(1L, strike.EnergySpent);
        Assert.Equal(2d, strike.ExecutionsPerDraw);
        Assert.Equal(12L, strike.EnemyHp);
        Reconciled(v);
    }

    [Fact]
    public void EngineAutoplayFromDrawIsNotADrawOrChosenPlay()
    {
        var session = Lab([CardId.Strike, CardId.Defend, CardId.Defend, CardId.Defend, CardId.Defend, CardId.Havoc]);
        Play(session, CardId.Havoc);
        var v = session.GetStatistics();
        var strike = Card(v, CardId.Strike);
        Assert.Equal(5L, v.Total.Drawn);
        Assert.Equal(0L, strike.Drawn);
        Assert.Null(strike.ExecutionsPerDraw);
        Assert.Equal(0L, strike.Chosen);
        Assert.Equal(1L, strike.AutoPlayed);
        Assert.Equal(1L, strike.Executions);
        Assert.Equal(0L, strike.EnergySpent);
        Assert.Equal(6L, strike.EnemyHp);
        Reconciled(v);
    }

    [Fact]
    public void PendingSelectionRecordsContinuationAndUnattributedPowerEffects()
    {
        var session = Lab([CardId.Strike, CardId.Strike, CardId.Defend, CardId.Defend, CardId.Defend, CardId.BurningPact],
            buffs: [new(BuffId.FeelNoPain, 3), new(BuffId.Juggernaut, 6)]);
        var opening = session.GetStatistics();
        Play(session, CardId.BurningPact);
        var pending = session.GetStatistics();
        Assert.Equal(DecisionType.SelectCard, session.GetView().Pending.Type);
        Assert.Equal(1L, pending.Total.Executions);
        Assert.Equal(0L, pending.Total.BlockGained);
        var selection = session.GetView().Actions[0].Action;
        Assert.True(session.TryApply(selection));
        var after = session.GetStatistics();
        Assert.Equal(3L, after.Unattributed.BlockGained);
        Assert.Equal(6L, after.Unattributed.EnemyHp);
        Assert.Equal(0L, Card(after, CardId.BurningPact).BlockGained);
        Assert.Equal(1L, after.Total.Executions);
        Assert.Equal(2L, after.RecordedDecisions);
        Reconciled(after);
        Assert.True(session.TryUndo()); EqualStats(pending, session.GetStatistics());
        Assert.True(session.TryUndo()); EqualStats(opening, session.GetStatistics());
        Assert.True(session.TryRedo()); Assert.True(session.TryRedo()); EqualStats(after, session.GetStatistics());
    }

    [Fact]
    public void FatalRetaliationAndFeedGainAreMeasuredWithoutInventedLaterEffects()
    {
        var session = Lab([CardId.Feed], enemyHp: 3);
        // Add actual Thorns to the enemy through a valid, detached checkpoint.
        var sim = new CombatSimulator(StarterData.Create());
        var state = session.CloneState();
        sim.ApplyBuff(state, state.EnemyIds[0], (int)BuffId.Thorns, 2);
        session.LoadSnapshot(session.CaptureSnapshot() with { Current = state.CaptureSnapshot() });
        Play(session, CardId.Feed);
        var v = session.GetStatistics();
        Assert.Equal(3L, v.Total.EnemyHp);
        Assert.Equal(7L, v.Total.Overkill);
        Assert.Equal(2L, v.IncomingHpLost);
        Assert.Equal(3L, v.HpGained);
        Assert.Equal(CombatOutcome.Victory, session.Outcome);
        Assert.Equal(1L, v.Total.Executions);
        Reconciled(v);
    }

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits)]
    [InlineData(CombatSearchMode.PimcWorldMean)]
    [InlineData(CombatSearchMode.PerfectIncumbent)]
    public void SearchRolloutsNeverCountOnlyAppliedRealActionDoes(CombatSearchMode mode)
    {
        var session = Lab([CardId.Strike], enemyHp: 6, hp: 6);
        var before = session.GetStatistics();
        var report = session.PrepareSearch(new CombatSearchOptions
        {
            Mode = mode, Iterations = 30, Worlds = 3, TimeLimitMilliseconds = 0
        }).Run();
        EqualStats(before, session.GetStatistics());
        Assert.True(session.TryApplyRecommendation(report));
        var after = session.GetStatistics();
        Assert.Equal(1L, after.RecordedDecisions);
        Assert.Equal(1L, after.Total.Executions);
        Assert.Equal(6L, after.Total.EnemyHp);
        Assert.Equal(1L, after.Total.Drawn);
        Reconciled(after);
    }

    [Fact]
    public void AutomaticPlayAndUndoAlternativeBranchCountExactlyOnce()
    {
        var session = Lab([CardId.Strike], enemyHp: 6, hp: 6);
        var before = session.GetStatistics();
        var run = new CombatAutoRun(session, new CombatAutoOptions
        {
            Mode = CombatAutoMode.OneAction, TotalTimeLimitMilliseconds = 0,
            Search = new() { Iterations = 30, TimeLimitMilliseconds = 0 }
        });
        Assert.NotNull(run.Accept(run.PrepareNext()!.Run()));
        var won = session.GetStatistics();
        Assert.Equal(1L, won.Total.Executions);
        Assert.True(session.TryUndo()); EqualStats(before, session.GetStatistics());
        Assert.False(session.TryApply(new(ActionType.PlayCard, int.MaxValue)));
        EqualStats(before, session.GetStatistics());
        Assert.True(session.TryRedo()); EqualStats(won, session.GetStatistics());
        Assert.True(session.TryUndo());
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var loss = session.GetStatistics();
        Assert.Equal(0L, loss.Total.Executions);
        Assert.Equal(6L, loss.IncomingHpLost);
        Assert.Equal(1L, loss.RecordedDecisions);
        Assert.False(session.CanRedo);
        Reconciled(loss);
    }

    [Fact]
    public void PrefixPruningDoesNotLoseAccumulatedStats()
    {
        var session = Lab([CardId.UnplayableStatus], hp: 100000);
        for (int i = 0; i < CombatSession.HistoryCapacity + 4; i++)
            Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var after = session.GetStatistics();
        Assert.Equal((long)CombatSession.HistoryCapacity + 4, after.RecordedDecisions);
        Assert.Equal(after.RecordedDecisions + 1, after.Total.Drawn);
        Assert.True(session.TryNavigateHistory(0));
        Assert.Equal(4L, session.GetStatistics().RecordedDecisions);
        Assert.Equal(5L, session.GetStatistics().Total.Drawn);
        Assert.True(session.TryNavigateHistory(CombatSession.HistoryCapacity));
        EqualStats(after, session.GetStatistics());
        Reconciled(after);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CheckpointAndReplayExplicitlyStartPartialCoverage(bool replay)
    {
        var session = Lab([CardId.Strike, CardId.Defend]);
        Play(session, CardId.Strike);
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var original = session.GetStatistics();
        var loaded = new CombatSession();
        if (replay)
        {
            loaded.LoadReplay(CombatReplayJson.Deserialize(CombatReplayJson.Serialize(session.CaptureReplay())));
            Assert.Equal(2L, loaded.GetStatistics().RecordedDecisions);
            Assert.Equal(original.Total.Drawn - 2, loaded.GetStatistics().Total.Drawn);
            Assert.Equal(original.Total.EnemyHp, loaded.GetStatistics().Total.EnemyHp);
            Assert.True(loaded.TryUndo());
            Assert.Equal(1L, loaded.GetStatistics().RecordedDecisions);
            Assert.True(loaded.TryRedo());
        }
        else
        {
            loaded.LoadSnapshot(session.CaptureSnapshot());
            Assert.Equal(0L, loaded.GetStatistics().Total.Drawn);
            Assert.Equal(0L, loaded.GetStatistics().Total.EnemyHp);
            Assert.Equal(0L, loaded.GetStatistics().RecordedDecisions);
            Assert.Equal((long)loaded.CloneState().Player.Energy, loaded.GetStatistics().StartingEnergy);
        }
        Assert.False(loaded.GetStatistics().FromCombatStart);
        Reconciled(loaded.GetStatistics());
        loaded.Reset();
        Assert.False(loaded.GetStatistics().FromCombatStart);
        Assert.Equal(0L, loaded.GetStatistics().Total.Drawn);
        Reconciled(loaded.GetStatistics());
    }

    [Fact]
    public void NoDrawPreventsPhantomDrawsAndBlockUsesActualModifiers()
    {
        var session = Lab([CardId.Strike, CardId.Strike, CardId.Strike,
            CardId.Defend, CardId.Defend, CardId.ShrugItOff, CardId.BattleTrance]);
        Play(session, CardId.BattleTrance);
        long afterDraw = session.GetStatistics().Total.Drawn;
        Assert.True(afterDraw >= 5);
        Play(session, CardId.ShrugItOff);
        var v = session.GetStatistics();
        Assert.Equal(afterDraw, v.Total.Drawn);
        Assert.Equal(8L, Card(v, CardId.ShrugItOff).BlockGained);
        Reconciled(v);
    }

    [Fact]
    public void FailedLoadDoesNotReplaceStatisticsOrRedo()
    {
        var session = Lab([CardId.Strike]);
        Play(session, CardId.Strike);
        Assert.True(session.TryUndo());
        var before = session.GetStatistics();
        long revision = session.Revision;
        Assert.Throws<InvalidDataException>(() => session.Load(session.GetInitialScenario() with { Deck = [] }));
        Assert.Throws<InvalidDataException>(() => session.LoadReplay(session.CaptureReplay() with { Cursor = -1 }));
        Assert.Equal(revision, session.Revision);
        Assert.True(session.CanRedo);
        EqualStats(before, session.GetStatistics());
    }

    [Fact]
    public void UpgradedVariantsAndIdentityRowsAreSeparate()
    {
        var session = new CombatSession();
        session.Load(ScenarioCatalog.CreateEditable(ScenarioId.Starter, 42) with
        {
            ShuffleDeck = false, Deck = [new(CardId.Strike), new(CardId.Strike, true)],
            Enemies = [new(100, 100)]
        });
        var view = session.GetView();
        foreach (var card in view.Hand)
            Assert.True(session.TryApply(view.Actions.First(a => a.Action.CardId == card.Id).Action));
        var v = session.GetStatistics();
        Assert.Equal(6L, Card(v, CardId.Strike).EnemyHp);
        Assert.Equal(9L, Card(v, CardId.Strike, true).EnemyHp);
        Assert.Equal(2, v.ByInstance.Count);
        Assert.Equal(2, v.ByDefinition.Count);
        Reconciled(v);
    }
}
