using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Workbench;
using Xunit;

public class WorkbenchAutoPlayTests
{
    private static CombatSession Make(CardId card = CardId.Strike, int playerHp = 6, int enemyHp = 6)
    {
        var session = new CombatSession();
        session.Load(ScenarioCatalog.CreateEditable(ScenarioId.Starter, 42) with
        {
            Name = "Automatic play fixture", ShuffleDeck = false,
            Deck = [new(card)], Player = new(playerHp, playerHp), Enemies = [new(enemyHp, enemyHp)]
        });
        return session;
    }

    private static CombatAutoOptions Options(CombatAutoMode mode = CombatAutoMode.UntilCombatEnd,
        CombatSearchMode searchMode = CombatSearchMode.InformationVisits) => new()
    {
        Mode = mode, TotalTimeLimitMilliseconds = 0,
        Search = new()
        {
            Mode = searchMode, Iterations = 30, Worlds = 3,
            RolloutWeight = 4, TimeLimitMilliseconds = 0, Seed = 123
        }
    };

    private static CombatAutoStep? Step(CombatAutoRun run)
    {
        var request = run.PrepareNext();
        return request is null ? null : run.Accept(request.Run());
    }

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits)]
    [InlineData(CombatSearchMode.InformationMean)]
    [InlineData(CombatSearchMode.PimcWorldMean)]
    [InlineData(CombatSearchMode.PimcVisits)]
    [InlineData(CombatSearchMode.PerfectVisits)]
    [InlineData(CombatSearchMode.PerfectIncumbent)]
    public void FreshSearchCommitsOnlyOneRealWinningAction(CombatSearchMode mode)
    {
        var session = Make();
        var before = session.CloneState();
        long revision = session.Revision;
        var run = new CombatAutoRun(session, Options(searchMode: mode));
        var request = run.PrepareNext()!;
        var report = request.Run();
        CombatStateAudit.Equal(before, session.CloneState());
        Assert.Equal(revision, session.Revision);
        Assert.Equal(0, run.CommittedDecisions);
        var step = Assert.IsType<CombatAutoStep>(run.Accept(report));
        Assert.Equal(ActionType.PlayCard, step.Action.Type);
        Assert.Equal(before.Turn, step.Turn);
        Assert.Equal(report, step.Report);
        Assert.Equal(report.CompletedIterations, run.CompletedIterations);
        Assert.Equal(report.Actions, run.SimulatedActions);
        Assert.Equal(1, run.CommittedDecisions);
        Assert.Equal(1, run.SearchesStarted);
        Assert.Equal(revision + 1, run.ExpectedRevision);
        Assert.Equal(session.Revision, run.ExpectedRevision);
        Assert.Equal(CombatAutoStopReason.Victory, run.StopReason);
        Assert.Null(run.PrepareNext());
        Assert.Null(run.Accept(report));
    }

    [Theory]
    [InlineData(CombatAutoMode.OneAction, 200, CombatAutoStopReason.SingleAction)]
    [InlineData(CombatAutoMode.UntilNextTurn, 200, CombatAutoStopReason.TurnChanged)]
    [InlineData(CombatAutoMode.UntilCombatEnd, 1, CombatAutoStopReason.DecisionLimit)]
    public void RealDecisionAndTurnLimitsStopWithoutAdditionalSearch(CombatAutoMode mode,
        int max, CombatAutoStopReason reason)
    {
        var session = Make(CardId.UnplayableStatus, 80, 200);
        int turn = session.Turn;
        long revision = session.Revision;
        var run = new CombatAutoRun(session, Options(mode) with { MaxDecisions = max });
        var step = Assert.IsType<CombatAutoStep>(Step(run));
        Assert.Equal(ActionType.EndTurn, step.Action.Type);
        Assert.Equal(turn + 1, session.Turn);
        Assert.Equal(revision + 1, session.Revision);
        Assert.Equal(CombatOutcome.Ongoing, session.Outcome);
        Assert.Equal(reason, run.StopReason);
        Assert.Null(Step(run));
        Assert.Equal(1, run.SearchesStarted);
    }

    [Fact]
    public void OneActionCanStopAtPendingSelectionWithoutEndingTurn()
    {
        var session = new CombatSession(ScenarioId.DPending, 50);
        int turn = session.Turn;
        var run = new CombatAutoRun(session, Options(CombatAutoMode.OneAction) with
        { Search = Options().Search with { Iterations = 120 } });
        var step = Assert.IsType<CombatAutoStep>(Step(run));
        Assert.Equal(ActionType.SelectCard, step.Action.Type);
        Assert.Equal(turn, session.Turn);
        Assert.Equal(CombatAutoStopReason.SingleAction, run.StopReason);
        Assert.Equal(1, run.CommittedDecisions);
        Assert.Null(run.PrepareNext());
    }

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits)]
    [InlineData(CombatSearchMode.InformationMean)]
    [InlineData(CombatSearchMode.PimcWorldMean)]
    [InlineData(CombatSearchMode.PimcVisits)]
    [InlineData(CombatSearchMode.PerfectVisits)]
    [InlineData(CombatSearchMode.PerfectIncumbent)]
    public void MultiDecisionRunMatchesExplicitFreshSearchAndApplication(CombatSearchMode mode)
    {
        var session = Make(CardId.Strike, 80, 18);
        var reference = Make(CardId.Strike, 80, 18);
        var options = Options(searchMode: mode) with { MaxDecisions = 10 };
        var run = new CombatAutoRun(session, options);
        int count = 0;
        while (run.IsRunning)
        {
            var expected = reference.PrepareSearch(options.Search with
            { Seed = unchecked(options.Search.Seed + (ulong)count) }).Run();
            var step = Step(run);
            if (expected.Recommendation is null)
            {
                Assert.Null(step);
                Assert.Equal(CombatAutoStopReason.NoRecommendation, run.StopReason);
                break;
            }
            Assert.NotNull(step);
            Assert.Equal(expected.Recommendation, step!.Action);
            Assert.Equal(expected.CompletedIterations, step.Report.CompletedIterations);
            Assert.Equal(expected.RootActions.ToArray(), step.Report.RootActions.ToArray());
            Assert.True(reference.TryApplyRecommendation(expected));
            CombatStateAudit.Equal(reference.CloneState(), session.CloneState());
            Assert.Equal(++count, run.CommittedDecisions);
        }
        Assert.True(count >= 2);
        Assert.InRange(count, 2, options.MaxDecisions);
        Assert.Equal(reference.Outcome, session.Outcome);
        Assert.Null(run.PrepareNext());
    }

    [Fact]
    public void DefeatStopsAndTerminalRunDoesNotStartSearch()
    {
        var session = Make(CardId.UnplayableStatus);
        var run = new CombatAutoRun(session, Options());
        Assert.NotNull(Step(run));
        Assert.Equal(CombatAutoStopReason.Defeat, run.StopReason);
        Assert.Equal(CombatOutcome.Defeat, session.Outcome);
        var terminal = new CombatAutoRun(session, Options());
        Assert.Equal(CombatAutoStopReason.Defeat, terminal.StopReason);
        Assert.Null(terminal.PrepareNext());
        Assert.Equal(0, terminal.SearchesStarted);
    }

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits)]
    [InlineData(CombatSearchMode.InformationMean)]
    [InlineData(CombatSearchMode.PimcWorldMean)]
    [InlineData(CombatSearchMode.PimcVisits)]
    [InlineData(CombatSearchMode.PerfectVisits)]
    [InlineData(CombatSearchMode.PerfectIncumbent)]
    public void MissingTerminalSampleStopsWithoutGuessing(CombatSearchMode mode)
    {
        var session = new CombatSession(ScenarioId.D, 50);
        var options = Options(searchMode: mode);
        options = options with { Search = options.Search with { MaxActions = options.Search.IsPimc ? 3 : 1 } };
        var before = session.CloneState();
        var revision = session.Revision;
        var run = new CombatAutoRun(session, options);
        Assert.Null(Step(run));
        Assert.Equal(CombatAutoStopReason.NoRecommendation, run.StopReason);
        Assert.Equal(0, run.CommittedDecisions);
        Assert.Equal(0, run.CompletedIterations);
        Assert.Equal(revision, session.Revision);
        CombatStateAudit.Equal(before, session.CloneState());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StrictWorldMeanAndExplicitFallbackUseUnchangedCoverageContract(bool fallback)
    {
        var session = Make();
        var options = Options(searchMode: CombatSearchMode.PimcWorldMean);
        options = options with { Search = options.Search with { Iterations = 3, AllowVisitsFallback = fallback } };
        var reference = session.PrepareSearch(options.Search).Run();
        var before = session.CloneState();
        var run = new CombatAutoRun(session, options);
        var step = Step(run);
        if (reference.Recommendation is null)
        {
            Assert.Null(step);
            Assert.Equal(CombatAutoStopReason.NoRecommendation, run.StopReason);
            Assert.Equal(0, run.VisitsFallbacks);
            CombatStateAudit.Equal(before, session.CloneState());
        }
        else
        {
            Assert.True(fallback);
            Assert.True(reference.UsedVisitsFallback);
            Assert.NotNull(step);
            Assert.Equal(reference.Recommendation, step!.Action);
            Assert.Equal(1, run.VisitsFallbacks);
        }
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("snapshot")]
    [InlineData("load")]
    [InlineData("play")]
    public void ExternalChangeInvalidatesEvenAlreadyCompletedReport(string change)
    {
        var session = Make();
        var run = new CombatAutoRun(session, Options());
        var report = run.PrepareNext()!.Run();
        switch (change)
        {
            case "reset": session.Reset(); break;
            case "snapshot": session.LoadSnapshot(session.CaptureSnapshot()); break;
            case "load": session.Load(session.GetInitialScenario()); break;
            case "play": Assert.True(session.TryApply(session.GetView().Actions[0].Action)); break;
        }
        var actual = session.CloneState();
        long revision = session.Revision;
        Assert.Null(run.Accept(report));
        Assert.Equal(CombatAutoStopReason.StateChanged, run.StopReason);
        Assert.Equal(0, run.CommittedDecisions);
        Assert.Equal(revision, session.Revision);
        CombatStateAudit.Equal(actual, session.CloneState());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrongRequestOrForeignSessionReportRejected(bool foreign)
    {
        var session = Make();
        var run = new CombatAutoRun(session, Options());
        var request = run.PrepareNext()!;
        var report = (foreign ? Make() : session).PrepareSearch(request.Options).Run();
        Assert.Equal(!foreign, session.IsCurrent(report));
        var before = session.CloneState();
        Assert.Null(run.Accept(report));
        Assert.Equal(CombatAutoStopReason.InvalidReport, run.StopReason);
        Assert.Equal(0, run.CommittedDecisions);
        CombatStateAudit.Equal(before, session.CloneState());
        Assert.Null(run.Accept(request.Run()));
    }

    [Theory]
    [InlineData("before")]
    [InlineData("result")]
    [InlineData("explicit")]
    [InlineData("worker")]
    public void CancellationNeverCommits(string when)
    {
        var session = Make();
        using var cts = new CancellationTokenSource();
        if (when == "before") cts.Cancel();
        var run = new CombatAutoRun(session, Options(), cts.Token);
        var before = session.CloneState();
        var request = run.PrepareNext();
        if (when == "before") Assert.Null(request);
        else
        {
            Assert.NotNull(request);
            CombatSearchReport report;
            if (when == "worker")
            {
                using var worker = new CancellationTokenSource();
                worker.Cancel();
                report = request!.Run(worker.Token);
            }
            else
            {
                report = request!.Run();
                if (when == "explicit") run.Cancel(); else cts.Cancel();
            }
            Assert.Null(run.Accept(report));
        }
        Assert.Equal(CombatAutoStopReason.Cancelled, run.StopReason);
        Assert.Equal(0, run.CommittedDecisions);
        CombatStateAudit.Equal(before, session.CloneState());
    }

    [Fact]
    public void ManualActionBetweenAutomaticStepsStopsRun()
    {
        var session = Make(CardId.UnplayableStatus, 80, 200);
        var run = new CombatAutoRun(session, Options());
        Assert.NotNull(Step(run));
        Assert.True(run.IsRunning);
        Assert.True(session.TryApply(session.GetView().Actions.Single().Action));
        Assert.Null(run.PrepareNext());
        Assert.Equal(CombatAutoStopReason.StateChanged, run.StopReason);
        Assert.Equal(1, run.CommittedDecisions);
    }

    [Fact]
    public void DuplicatePrepareRefusedAndWorkerFailureStops()
    {
        var session = Make();
        var run = new CombatAutoRun(session, Options());
        var request = run.PrepareNext()!;
        Assert.Throws<InvalidOperationException>(() => run.PrepareNext());
        run.FailSearch(request, new InvalidOperationException("test failure"));
        Assert.Equal(CombatAutoStopReason.SearchFailed, run.StopReason);
        Assert.Contains("test failure", run.Detail);
        Assert.Null(run.Accept(request.Run()));
        Assert.Equal(0, run.CommittedDecisions);
    }

    [Fact]
    public void UnsupportedPendingContextStopsWithoutPrivilegedFallback()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var state = new CombatState(55);
        state.CreateCreature(EntityType.Player, 0, 80);
        state.CreateCreature(EntityType.Enemy, 0, 200);
        sim.StartCombat(state);
        state.CreateCard((int)CardId.Strike, PileType.Draw);
        state.CreateCard((int)CardId.BurningPact, PileType.Draw);
        state.CreateCard((int)CardId.Defend, PileType.Hand);
        int cascade = state.CreateCard((int)CardId.Cascade, PileType.Hand);
        sim.ApplyAction(state, new(ActionType.PlayCard, cascade));
        var session = new CombatSession();
        session.LoadSnapshot(session.CaptureSnapshot() with { Current = state.CaptureSnapshot() });
        var before = session.CloneState();
        var run = new CombatAutoRun(session, Options());
        Assert.Null(run.PrepareNext());
        Assert.Equal(CombatAutoStopReason.DecisionUnavailable, run.StopReason);
        Assert.Contains("Restricted search is unavailable", run.Detail);
        Assert.Equal(0, run.SearchesStarted);
        CombatStateAudit.Equal(before, session.CloneState());
    }

    private sealed class ManualClock : TimeProvider
    {
        public long Milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    [Theory]
    [InlineData(0, 1000, 1000)]
    [InlineData(100, 1000, 100)]
    [InlineData(2000, 1000, 1000)]
    [InlineData(0, 300000, 120000)]
    [InlineData(0, 0, 0)]
    public void PerSearchTimeClampedToRemainingTotal(int perSearch, int total, int expected)
    {
        var options = Options() with { TotalTimeLimitMilliseconds = total };
        options = options with { Search = options.Search with { TimeLimitMilliseconds = perSearch } };
        var run = new CombatAutoRun(Make(), options, clock: new ManualClock());
        Assert.Equal(expected, run.PrepareNext()!.Options.TimeLimitMilliseconds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeadlineRejectsLateReportOrPreventsStarting(bool afterPrepare)
    {
        var session = Make();
        var clock = new ManualClock();
        var run = new CombatAutoRun(session, Options() with { TotalTimeLimitMilliseconds = 1000 }, clock: clock);
        var before = session.CloneState();
        if (afterPrepare)
        {
            clock.Milliseconds = 400;
            var request = run.PrepareNext()!;
            Assert.Equal(600, request.Options.TimeLimitMilliseconds);
            var report = request.Run();
            clock.Milliseconds = 1000;
            Assert.Null(run.Accept(report));
        }
        else
        {
            clock.Milliseconds = 1000;
            Assert.Null(run.PrepareNext());
        }
        Assert.Equal(CombatAutoStopReason.TimeLimit, run.StopReason);
        Assert.Equal(0, run.CommittedDecisions);
        CombatStateAudit.Equal(before, session.CloneState());
        clock.Milliseconds = 2000;
        Assert.Equal(TimeSpan.FromSeconds(1), run.Elapsed);
    }

    [Fact]
    public void NextDecisionUsesRemainingTimeAndIndependentWrappingSeed()
    {
        var clock = new ManualClock();
        var options = Options() with { TotalTimeLimitMilliseconds = 2000 };
        options = options with { Search = options.Search with { Seed = ulong.MaxValue } };
        var session = Make(CardId.UnplayableStatus, 80, 200);
        var run = new CombatAutoRun(session, options, clock: clock);
        var first = run.PrepareNext()!;
        Assert.Equal(ulong.MaxValue, first.Options.Seed);
        Assert.NotNull(run.Accept(first.Run()));
        clock.Milliseconds = 700;
        var second = run.PrepareNext()!;
        Assert.Equal(0ul, second.Options.Seed);
        Assert.Equal(1300, second.Options.TimeLimitMilliseconds);
        clock.Milliseconds = 2000;
        Assert.Null(run.Accept(second.Run()));
        Assert.Equal(CombatAutoStopReason.TimeLimit, run.StopReason);
        Assert.Equal(1, run.CommittedDecisions);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(10001, 0)]
    [InlineData(200, -1)]
    [InlineData(200, 3600001)]
    public void InvalidRunLimitsRejectedWithoutMutation(int decisions, int time)
    {
        var session = Make();
        var before = session.CloneState();
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatAutoRun(session,
            Options() with { MaxDecisions = decisions, TotalTimeLimitMilliseconds = time }));
        CombatStateAudit.Equal(before, session.CloneState());
    }
}
