using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using SpireSim2.Workbench;
using Xunit;

public class WorkbenchSearchTests
{
    private static CombatSession Tiny()
    {
        var session = new CombatSession();
        session.Load(ScenarioCatalog.CreateEditable(ScenarioId.Starter, 42) with
        {
            Name = "Two actions", ShuffleDeck = false,
            Deck = [new(CardId.Strike)], Player = new(6, 6), Enemies = [new(6, 6)]
        });
        return session;
    }

    private static CombatSearchOptions Options(CombatSearchMode mode = CombatSearchMode.InformationVisits) => new()
    {
        Mode = mode, Iterations = 30, Worlds = 3, RolloutWeight = 4,
        TimeLimitMilliseconds = 0, Seed = 123
    };

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits)]
    [InlineData(CombatSearchMode.InformationMean)]
    [InlineData(CombatSearchMode.PimcWorldMean)]
    [InlineData(CombatSearchMode.PimcVisits)]
    [InlineData(CombatSearchMode.PerfectVisits)]
    [InlineData(CombatSearchMode.PerfectIncumbent)]
    public void AllModesRecommendWinningActionWithoutMutatingUntilExplicitApply(CombatSearchMode mode)
    {
        var session = Tiny();
        var before = session.CloneState();
        long revision = session.Revision;
        var report = session.PrepareSearch(Options(mode)).Run();
        Assert.Equal(revision, session.Revision);
        CombatStateAudit.Equal(before, session.CloneState());
        var strike = session.GetView().Actions.Single(r => r.Action.Type == ActionType.PlayCard);
        Assert.Equal(strike.Action, report.Recommendation);
        Assert.Equal(30, report.CompletedIterations);
        Assert.Equal(0, report.IncompleteIterations);
        Assert.Equal(2, report.RootActions.Count);
        Assert.Equal(30, report.RootActions.Sum(r => r.Visits));
        Assert.Single(report.RootActions.Where(r => r.Recommended));
        Assert.Equal(1d, report.RootActions.Single(r => r.Recommended).MeanFitness);
        Assert.Equal(-1d, report.RootActions.Single(r => !r.Recommended).MeanFitness);
        Assert.True(session.IsCurrent(report));
        if (mode is CombatSearchMode.PimcVisits or CombatSearchMode.PimcWorldMean)
        {
            Assert.Equal(3, report.WorldsSearched);
            Assert.Equal(3, report.CompleteWorlds);
            Assert.True(report.AllWorldMeansComparable == true);
            Assert.All(report.RootActions, r => Assert.Equal(3, r.SampledWorlds));
        }
        else
        {
            Assert.Null(report.WorldsSearched);
            Assert.All(report.RootActions, r => Assert.Null(r.SampledWorlds));
        }
        Assert.True(session.TryApplyRecommendation(report));
        Assert.Equal(CombatOutcome.Victory, session.GetView().Outcome);
        Assert.False(session.TryApplyRecommendation(report));
        Assert.Throws<InvalidOperationException>(() => session.PrepareSearch(Options(mode)));
        session.Reset();
        CombatStateAudit.Equal(before, session.CloneState());
        Assert.False(session.IsCurrent(report));
        Assert.False(session.TryApplyRecommendation(report));
    }

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits)]
    [InlineData(CombatSearchMode.InformationMean)]
    [InlineData(CombatSearchMode.PimcWorldMean)]
    [InlineData(CombatSearchMode.PimcVisits)]
    [InlineData(CombatSearchMode.PerfectVisits)]
    [InlineData(CombatSearchMode.PerfectIncumbent)]
    public void AdapterMatchesExistingAlgorithmsOnPendingFixture(CombatSearchMode mode)
    {
        var session = new CombatSession(ScenarioId.DPending, 50);
        var state = session.CloneState();
        var sim = new CombatSimulator(StarterData.Create());
        var options = Options(mode) with { Iterations = 120 };
        var report = session.PrepareSearch(options).Run();
        var limits = new MctsLimits(options.IterationsPerTree,
            options.MaxActions / (options.IsPimc ? options.Worlds : 1), options.MaxTrajectoryActions);
        var expectedActions = CombatStateAudit.Actions(sim, state);
        Assert.Equal(expectedActions, report.RootActions.Select(r => r.Action).ToArray());
        if (options.IsPimc)
        {
            var reference = new PimcSearch(sim).Search(new PimcRequest(new CombatObservation(sim, state),
                options.Worlds, limits, new HpEvaluator(), options.Seed,
                mode == CombatSearchMode.PimcWorldMean ? PimcAggregation.WorldMean : PimcAggregation.Visits)
            { RolloutWeight = options.RolloutWeight });
            Assert.Equal(reference.Recommendation, report.Recommendation);
            Assert.Equal(reference.CompletedIterations, report.CompletedIterations);
            Assert.Equal(reference.Actions, report.Actions);
            foreach (var row in report.RootActions)
            {
                var stat = reference.RootActions.Single(r => r.Action == row.Action);
                Assert.Equal(stat.Visits, row.Visits);
                Assert.Equal(stat.SampledWorlds, row.SampledWorlds);
                Assert.Equal(stat.MeanFitness, row.MeanFitness);
            }
        }
        else
        {
            MctsResult reference = options.IsPrivileged
                ? new MonteCarloTreeSearch(sim).SearchWithRolloutWeight(new MctsRequest(state, limits,
                    new HpEvaluator(), options.Seed, CaptureBest: mode == CombatSearchMode.PerfectIncumbent, RandomTies: true), options.RolloutWeight)
                : new InformationSetMonteCarloTreeSearch(sim).Search(new InformationSearchRequest(new CombatObservation(sim, state),
                    limits, new HpEvaluator(), options.Seed, RecommendByMean: mode == CombatSearchMode.InformationMean)
                    { RolloutWeight = options.RolloutWeight });
            CombatAction? expected = mode == CombatSearchMode.PerfectIncumbent
                ? (reference.BestPath.Length > 0 ? reference.BestPath[0] : null)
                : reference.Recommendation;
            Assert.Equal(expected, report.Recommendation);
            Assert.Equal(reference.CompletedIterations, report.CompletedIterations);
            Assert.Equal(reference.Actions, report.Actions);
            foreach (var row in report.RootActions)
            {
                var stat = reference.RootActions.SingleOrDefault(r => r.Action == row.Action);
                Assert.Equal(stat.Visits, row.Visits);
                Assert.Equal(stat.MeanFitness, row.MeanFitness);
            }
        }
        CombatStateAudit.Equal(state, session.CloneState());
    }

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits)]
    [InlineData(CombatSearchMode.InformationMean)]
    [InlineData(CombatSearchMode.PimcWorldMean)]
    [InlineData(CombatSearchMode.PimcVisits)]
    public void RestrictedResultsInvariantToRealDrawOrderAndRng(CombatSearchMode mode)
    {
        var a = new CombatSession(ScenarioId.D, 50);
        var b = new CombatSession();
        var doc = a.CaptureSnapshot();
        var changed = doc.Current;
        Array.Reverse(changed.Piles[(int)PileType.Draw]);
        changed = changed with
        {
            DeckRng = new(ulong.MaxValue, 11),
            EnemyRng = new(ulong.MaxValue - 1, 13),
            EffectRng = new(ulong.MaxValue - 2, 15)
        };
        b.LoadSnapshot(doc with { Current = changed });
        Assert.NotEqual(a.CloneState().DeckRng, b.CloneState().DeckRng);
        Assert.False(a.CloneState().Pile(PileType.Draw).SequenceEqual(b.CloneState().Pile(PileType.Draw)));
        _ = b.GetView(revealDrawOrder: true); // debug view is not search input
        var options = Options(mode) with { Iterations = 120 };
        var first = a.PrepareSearch(options).Run();
        var second = b.PrepareSearch(options).Run();
        Assert.Equal(first.Recommendation, second.Recommendation);
        Assert.Equal(first.RootActions.ToArray(), second.RootActions.ToArray());
        Assert.Equal(first.CompletedIterations, second.CompletedIterations);
        Assert.Equal(first.Actions, second.Actions);
        Assert.Equal(first.Wins, second.Wins);
        Assert.Equal(first.Losses, second.Losses);
    }

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits)]
    [InlineData(CombatSearchMode.InformationMean)]
    [InlineData(CombatSearchMode.PimcWorldMean)]
    [InlineData(CombatSearchMode.PimcVisits)]
    [InlineData(CombatSearchMode.PerfectVisits)]
    [InlineData(CombatSearchMode.PerfectIncumbent)]
    public void PreCancelledSearchNeverOffersAction(CombatSearchMode mode)
    {
        var session = Tiny();
        var original = session.CloneState();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var report = session.PrepareSearch(Options(mode)).Run(cts.Token);
        Assert.True(report.Cancelled);
        Assert.Null(report.Recommendation);
        Assert.Equal(0, report.CompletedIterations);
        Assert.Equal(2, report.RootActions.Count);
        Assert.All(report.RootActions, row => { Assert.False(row.Recommended); Assert.Equal(0, row.Visits); Assert.Null(row.MeanFitness); });
        Assert.False(session.TryApplyRecommendation(report));
        CombatStateAudit.Equal(original, session.CloneState());
    }

    [Theory]
    [InlineData("action")]
    [InlineData("reset")]
    [InlineData("built-in")]
    [InlineData("custom")]
    [InlineData("snapshot")]
    public void AnyCommittedMutationInvalidatesEvenIdenticalActionOrReset(string operation)
    {
        var session = Tiny();
        var request = session.PrepareSearch(Options());
        var ready = request.Run();
        switch (operation)
        {
            case "action": Assert.True(session.TryApply(new(ActionType.EndTurn))); break;
            case "reset": session.Reset(); break;
            case "built-in": session.Load(ScenarioId.Starter, 42); break;
            case "custom": session.Load(session.GetInitialScenario()); break;
            case "snapshot": session.LoadSnapshot(session.CaptureSnapshot()); break;
        }
        var actual = session.CloneState();
        // Request may finish AFTER the session changed: detached input still
        // yields same deterministic result but cannot act on newer revision.
        var late = request.Run();
        Assert.Equal(ready.RootActions.ToArray(), late.RootActions.ToArray());
        Assert.Equal(ready.Recommendation, late.Recommendation);
        Assert.False(session.IsCurrent(late));
        Assert.False(session.TryApplyRecommendation(late));
        CombatStateAudit.Equal(actual, session.CloneState());
    }

    [Fact]
    public async Task PreparedRequestCanRunOnWorkerWhileOwnerChangesState()
    {
        var session = Tiny();
        var request = session.PrepareSearch(Options());
        using var gate = new ManualResetEventSlim();
        var worker = Task.Run(() => { gate.Wait(); return request.Run(); });
        session.Reset(); // before freeing worker to guarantee the stale-result case
        gate.Set();
        var actual = session.CloneState();
        var report = await worker;
        Assert.NotNull(report.Recommendation);
        Assert.False(session.IsCurrent(report));
        Assert.False(session.TryApplyRecommendation(report));
        CombatStateAudit.Equal(actual, session.CloneState());
    }

    [Fact]
    public void ForeignSessionReportAndFailedChangesAreIsolated()
    {
        var a = Tiny(); var b = Tiny();
        Assert.Equal(a.Revision, b.Revision);
        var report = a.PrepareSearch(Options()).Run();
        Assert.False(b.IsCurrent(report));
        Assert.False(b.TryApplyRecommendation(report));
        long revision = a.Revision;
        Assert.False(a.TryApply(new(ActionType.PlayCard, int.MaxValue)));
        Assert.Throws<InvalidDataException>(() => a.Load(a.GetInitialScenario() with { Deck = [] }));
        Assert.Throws<InvalidDataException>(() => a.LoadSnapshot(a.CaptureSnapshot() with { Format = "invalid" }));
        Assert.Equal(revision, a.Revision);
        Assert.True(a.IsCurrent(report));
        Assert.True(a.TryApplyRecommendation(report));
    }

    [Fact]
    public void RestrictedNestedSelectionFailsExplicitlyButPrivilegedModeIsAvailable()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(55);
        s.CreateCreature(EntityType.Player, 0, 80);
        s.CreateCreature(EntityType.Enemy, 0, 200);
        sim.StartCombat(s);
        s.CreateCard((int)CardId.Strike, PileType.Draw);
        s.CreateCard((int)CardId.BurningPact, PileType.Draw);
        s.CreateCard((int)CardId.Defend, PileType.Hand);
        int cascade = s.CreateCard((int)CardId.Cascade, PileType.Hand);
        sim.ApplyAction(s, new(ActionType.PlayCard, cascade));
        Assert.Equal(DecisionType.SelectCard, s.PendingDecision.Type);
        Assert.True(s.Pile(PileType.Play).Length > 1);
        var session = new CombatSession();
        session.LoadSnapshot(session.CaptureSnapshot() with { Current = s.CaptureSnapshot() });
        var before = session.CloneState();
        var error = Assert.Throws<InvalidOperationException>(() => session.PrepareSearch(Options()));
        Assert.Contains("Restricted search is unavailable", error.Message);
        var report = session.PrepareSearch(Options(CombatSearchMode.PerfectVisits) with { Iterations = 2 }).Run();
        Assert.True(report.Options.IsPrivileged);
        Assert.Equal(CombatStateAudit.Actions(sim, s), report.RootActions.Select(r => r.Action).ToArray());
        CombatStateAudit.Equal(before, session.CloneState());
    }

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits)]
    [InlineData(CombatSearchMode.InformationMean)]
    [InlineData(CombatSearchMode.PimcWorldMean)]
    [InlineData(CombatSearchMode.PimcVisits)]
    [InlineData(CombatSearchMode.PerfectVisits)]
    [InlineData(CombatSearchMode.PerfectIncumbent)]
    public void ActionBudgetWithoutTerminalSamplesDoesNotInventRecommendation(CombatSearchMode mode)
    {
        var session = new CombatSession(ScenarioId.D, 50);
        var options = Options(mode);
        options = options with { MaxActions = options.IsPimc ? options.Worlds : 1 };
        var before = session.CloneState();
        var report = session.PrepareSearch(options).Run();
        Assert.Equal(0, report.CompletedIterations);
        Assert.True(report.IncompleteIterations > 0);
        Assert.Null(report.Recommendation);
        Assert.All(report.RootActions, r => { Assert.Equal(0, r.Visits); Assert.Null(r.MeanFitness); });
        Assert.False(session.TryApplyRecommendation(report));
        CombatStateAudit.Equal(before, session.CloneState());
    }

    [Fact]
    public void StrictWorldMeanMissingRecommendationIsNotSilentlyReplaced()
    {
        var session = Tiny();
        var options = Options(CombatSearchMode.PimcWorldMean) with { Iterations = 3, Worlds = 3 };
        var strict = session.PrepareSearch(options).Run();
        Assert.Null(strict.Recommendation); // precisely one root sample per world; two distinct actions
        Assert.False(strict.UsedVisitsFallback);
        Assert.False(strict.AllWorldMeansComparable == true);
        Assert.False(session.TryApplyRecommendation(strict));
        var optIn = session.PrepareSearch(options with { AllowVisitsFallback = true }).Run();
        if (optIn.RootActions.All(r => r.Visits > 0))
        {
            Assert.True(optIn.UsedVisitsFallback);
            Assert.NotNull(optIn.Recommendation);
        }
        else
        {
            Assert.Null(optIn.Recommendation);
            Assert.False(optIn.UsedVisitsFallback);
        }
        Assert.Equal(strict.RootActions.Select(r => r.Visits), optIn.RootActions.Select(r => r.Visits));
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    public void FallbackRequiresExplicitOptInEveryActionSampledAndNoCancellation(
        bool optIn, bool cancelled, bool missing, bool expectFallback)
    {
        var end = new CombatAction(ActionType.EndTurn);
        var strike = new CombatAction(ActionType.PlayCard, 2, 1);
        var result = new PimcResult(null, new PimcActionStatistics[]
        {
            new(end, missing ? 0 : 2, missing ? 0 : 1, missing ? null : -1),
            new(strike, 5, 2, 1)
        }, 2, 0, 7, 7, cancelled, TimeSpan.Zero);
        var (action, fallback) = PreparedCombatSearch.PimcRecommendation(result,
            Options(CombatSearchMode.PimcWorldMean) with { AllowVisitsFallback = optIn }, cancelled);
        Assert.Equal(expectFallback, fallback);
        Assert.Equal(expectFallback ? strike : (CombatAction?)null, action);
    }

    [Fact]
    public void FallbackTieUsesStableRootOrderAndDoesNotReplaceStrictWinner()
    {
        var end = new CombatAction(ActionType.EndTurn);
        var strike = new CombatAction(ActionType.PlayCard, 2, 1);
        var result = new PimcResult(null, [new(end, 2, 1, -1), new(strike, 2, 1, 1)],
            1, 0, 4, 4, false, TimeSpan.Zero);
        var opts = Options(CombatSearchMode.PimcWorldMean) with { AllowVisitsFallback = true };
        Assert.Equal(((CombatAction?)end, true), PreparedCombatSearch.PimcRecommendation(result, opts, false));
        Assert.Equal(((CombatAction?)strike, false), PreparedCombatSearch.PimcRecommendation(result with { Recommendation = strike }, opts, false));
    }

    [Fact]
    public void PooledWorldBudgetRoundsDownAndNoTimeLimitIsExplicit()
    {
        var session = Tiny();
        var options = Options(CombatSearchMode.PimcVisits) with { Iterations = 10, Worlds = 3 };
        Assert.Equal(3, options.IterationsPerTree);
        Assert.Equal(9, options.PlannedIterations);
        var result = session.PrepareSearch(options).Run();
        Assert.Equal(9, result.CompletedIterations);
        Assert.Equal(3, result.CompleteWorlds);
        Assert.Equal(0, result.Options.TimeLimitMilliseconds);
    }

    [Theory]
    [InlineData("mode")]
    [InlineData("iterations")]
    [InlineData("worlds")]
    [InlineData("world-split")]
    [InlineData("time")]
    [InlineData("weight")]
    [InlineData("actions")]
    [InlineData("trajectory")]
    [InlineData("fallback")]
    public void InvalidSearchSettingsDoNotMutateSession(string invalid)
    {
        var session = Tiny();
        var before = session.CloneState();
        long revision = session.Revision;
        var valid = Options();
        var options = invalid switch
        {
            "mode" => valid with { Mode = (CombatSearchMode)999 },
            "iterations" => valid with { Iterations = 0 },
            "worlds" => valid with { Worlds = 0 },
            "world-split" => valid with { Mode = CombatSearchMode.PimcVisits, Iterations = 1, Worlds = 3 },
            "time" => valid with { TimeLimitMilliseconds = -1 },
            "weight" => valid with { RolloutWeight = 0 },
            "actions" => valid with { MaxActions = 0 },
            "trajectory" => valid with { MaxTrajectoryActions = 0 },
            "fallback" => valid with { AllowVisitsFallback = true },
            _ => throw new ArgumentOutOfRangeException(nameof(invalid))
        };
        Assert.ThrowsAny<ArgumentException>(() => session.PrepareSearch(options));
        Assert.Equal(revision, session.Revision);
        CombatStateAudit.Equal(before, session.CloneState());
    }

    [Fact]
    public void HumanizedCardNamesUsedByEditorAndCombatView()
    {
        Assert.Equal("Expect A Fight", DisplayNames.Card(CardId.ExpectAFight));
        Assert.Equal("Sword Boomerang", DisplayNames.Card(CardId.SwordBoomerang));
        Assert.Equal("HP Loss", DisplayNames.Humanize("HPLoss"));
        var session = Tiny();
        session.Load(session.GetInitialScenario() with
        {
            Deck = [new(CardId.ExpectAFight, true)], Enemies = [new(100, 100)], Player = new(80, 80)
        });
        Assert.Equal("Expect A Fight+", session.GetView().Hand.Single().Name);
        Assert.Contains(session.GetView().Actions, a => a.Label.Contains("Expect A Fight+"));
        // Enum identifiers and recipe JSON unchanged.
        Assert.Contains("\"ExpectAFight\"", ScenarioJson.Serialize(session.GetInitialScenario()));
    }
}
