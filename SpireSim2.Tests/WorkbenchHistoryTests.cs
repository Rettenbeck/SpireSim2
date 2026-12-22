using System.Text.Json.Nodes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using SpireSim2.Workbench;
using Xunit;

public class WorkbenchHistoryTests
{
    private static void Equal(CombatState a, CombatState b)
    {
        CombatStateAudit.Equal(a, b);
        Assert.Equal(new ExactStateKeyBuffer().CreateProbe(a).Freeze(),
            new ExactStateKeyBuffer().CreateProbe(b).Freeze());
    }

    private static CombatSession Lab(ScenarioCard[] deck, int hp = 80, int enemyHp = 200, int count = 1)
    {
        var session = new CombatSession();
        session.Load(ScenarioCatalog.CreateEditable(ScenarioId.Starter, ulong.MaxValue) with
        {
            Name = "History lab", ShuffleDeck = false, Deck = deck,
            Player = new(hp, hp), Enemies = Enumerable.Range(0, count)
                .Select(_ => new ScenarioEnemy(enemyHp, enemyHp)).ToArray()
        });
        return session;
    }

    private static CombatSearchOptions SearchOptions(CombatSearchMode mode = CombatSearchMode.InformationVisits) => new()
    {
        Mode = mode, Iterations = 30, Worlds = 3, RolloutWeight = 4,
        TimeLimitMilliseconds = 0, Seed = ulong.MaxValue
    };

    private static CombatAction Card(CombatSession session, string name) =>
        session.GetView().Actions.First(a => a.Action.Type == ActionType.PlayCard &&
            a.Label.StartsWith("Play " + name, StringComparison.Ordinal)).Action;

    [Theory]
    [InlineData(ScenarioId.Starter)]
    [InlineData(ScenarioId.A)]
    [InlineData(ScenarioId.B)]
    [InlineData(ScenarioId.C)]
    [InlineData(ScenarioId.D)]
    [InlineData(ScenarioId.DPending)]
    public void AllBoundariesUndoRedoAndJumpExactly(ScenarioId scenario)
    {
        var session = new CombatSession(scenario, 50);
        var states = new List<CombatState> { session.CloneState() };
        for (int i = 0; i < 10 && session.Outcome == CombatOutcome.Ongoing; i++)
        {
            var actions = session.GetView().Actions;
            Assert.True(session.TryApply(actions[i % actions.Count].Action));
            states.Add(session.CloneState());
        }
        int count = states.Count - 1;
        Assert.True(count > 0);
        Assert.Equal(count, session.HistoryCount);
        Assert.Equal(count, session.HistoryPosition);
        Assert.False(session.CanRedo);
        var initialRows = session.GetHistory();
        Assert.All(initialRows, row => Assert.True(row.Applied));
        for (int i = count - 1; i >= 0; --i)
        {
            long rev = session.Revision;
            Assert.True(session.TryUndo());
            Assert.Equal(rev + 1, session.Revision);
            Assert.Equal(i, session.HistoryPosition);
            Equal(states[i], session.CloneState());
        }
        Assert.False(session.TryUndo());
        Assert.False(session.CanUndo);
        Assert.All(session.GetHistory(), row => Assert.False(row.Applied));
        for (int i = 1; i <= count; i++)
        {
            Assert.True(session.TryRedo());
            Equal(states[i], session.CloneState());
        }
        Assert.False(session.TryRedo());
        Assert.True(session.TryNavigateHistory(0));
        Assert.True(session.TryNavigateHistory(count));
        Equal(states[count], session.CloneState());
        Assert.Equal(initialRows.ToArray(), session.GetHistory().ToArray());
    }

    [Theory]
    [InlineData("Infernal Blade")]
    [InlineData("Sword Boomerang")]
    [InlineData("End turn")]
    public void ReplayingRandomActionAfterUndoRestoresRngAndEntityAllocation(string name)
    {
        var session = Lab([new(CardId.Strike), new(CardId.Defend), new(CardId.InfernalBlade, true),
            new(CardId.SwordBoomerang)], enemyHp: 200, count: 2);
        var before = session.CloneState();
        var action = name == "End turn" ? new CombatAction(ActionType.EndTurn) : Card(session, name);
        Assert.True(session.TryApply(action));
        var after = session.CloneState();
        Assert.True(session.TryUndo());
        Equal(before, session.CloneState());
        Assert.True(session.TryRedo());
        Equal(after, session.CloneState());
        Assert.True(session.TryUndo());
        Assert.True(session.TryApply(action)); // fresh execution from exact old boundary, not redo
        Equal(after, session.CloneState());
        Assert.Equal(1, session.HistoryCount);
        Assert.False(session.CanRedo);
    }

    [Fact]
    public void SuspendedSelectionAndAlternativeChoiceBranchAreExact()
    {
        var session = Lab([new(CardId.BurningPact), new(CardId.Strike), new(CardId.Defend), new(CardId.Bash)]);
        var opening = session.CloneState();
        Assert.True(session.TryApply(Card(session, "Burning Pact")));
        var pending = session.CloneState();
        Assert.Equal(DecisionType.SelectCard, pending.PendingDecision.Type);
        var choices = session.GetView().Actions;
        Assert.True(choices.Count >= 2);
        Assert.True(session.TryApply(choices[0].Action));
        var chosen = session.CloneState();
        Assert.True(session.TryUndo());
        Equal(pending, session.CloneState());
        Assert.True(session.TryUndo());
        Equal(opening, session.CloneState());
        Assert.True(session.TryRedo());
        Equal(pending, session.CloneState());
        Assert.True(session.TryRedo());
        Equal(chosen, session.CloneState());
        Assert.True(session.TryUndo());
        long revision = session.Revision;
        Assert.False(session.TryApply(new(ActionType.EndTurn)));
        Assert.Equal(revision, session.Revision);
        Assert.True(session.CanRedo);
        Assert.True(session.TryApply(choices[1].Action));
        Assert.Equal(2, session.HistoryCount);
        Assert.False(session.CanRedo);
        Assert.Equal(choices[1].Action, session.GetHistory()[1].Decision.Action);
        Assert.NotEqual(new ExactStateKeyBuffer().CreateProbe(chosen).Freeze(),
            new ExactStateKeyBuffer().CreateProbe(session.CloneState()).Freeze());
        session.Reset();
        Equal(opening, session.CloneState());
        Assert.Empty(session.GetHistory());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedOrOptionalSuspendedCheckpointReplay(bool optional)
    {
        var sim = new CombatSimulator(StarterData.Create());
        var state = new CombatState(55);
        state.CreateCreature(EntityType.Player, 0, 80);
        state.CreateCreature(EntityType.Enemy, 0, 200);
        sim.StartCombat(state);
        state.CreateCard((int)CardId.Strike, PileType.Draw);
        state.CreateCard((int)CardId.BurningPact, PileType.Draw);
        int defend = state.CreateCard((int)CardId.Defend, PileType.Hand);
        int cascade = state.CreateCard((int)CardId.Cascade, PileType.Hand);
        sim.ApplyAction(state, new(ActionType.PlayCard, cascade));
        Assert.Equal(DecisionType.SelectCard, state.PendingDecision.Type);
        Assert.True(state.Pile(PileType.Play).Length > 1);
        // Optional variant is a synthetic continuation test, not a game rule.
        var checkpoint = state.CaptureSnapshot();
        if (optional) checkpoint = checkpoint with { PendingDecision = checkpoint.PendingDecision with { Optional = true } };
        state = CombatState.RestoreSnapshot(checkpoint, StarterData.Create());
        var session = new CombatSession();
        session.LoadSnapshot(session.CaptureSnapshot() with { Current = checkpoint });
        var choice = optional ? new CombatAction(ActionType.FinishSelection) : new CombatAction(ActionType.SelectCard, defend);
        Assert.True(session.TryApply(choice));
        var end = session.CloneState();
        Assert.True(session.TryUndo());
        Equal(state, session.CloneState());
        var restored = new CombatSession();
        restored.LoadReplay(CombatReplayJson.Deserialize(CombatReplayJson.Serialize(session.CaptureReplay())));
        Equal(state, restored.CloneState());
        Assert.True(restored.TryRedo());
        Equal(end, restored.CloneState());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UndoAndReplayTerminalWinOrLoss(bool win)
    {
        var session = Lab([new(win ? CardId.Strike : CardId.UnplayableStatus)], hp: 6, enemyHp: 6);
        var start = session.CloneState();
        Assert.True(session.TryApply(win ? Card(session, "Strike") : new(ActionType.EndTurn)));
        var end = session.CloneState();
        Assert.Equal(win ? CombatOutcome.Victory : CombatOutcome.Defeat, session.Outcome);
        Assert.Equal(session.Outcome, session.GetHistory().Single().Outcome);
        Assert.True(session.TryUndo());
        Equal(start, session.CloneState());
        var restored = new CombatSession();
        restored.LoadReplay(CombatReplayJson.Deserialize(CombatReplayJson.Serialize(session.CaptureReplay())));
        Equal(start, restored.CloneState());
        Assert.True(restored.TryRedo());
        Equal(end, restored.CloneState());
        Assert.True(session.TryRedo());
        Equal(end, session.CloneState());
        Assert.False(session.TryApply(new(ActionType.EndTurn)));
        Assert.Equal(1, session.HistoryCount);
    }

    [Theory]
    [InlineData(ScenarioId.Starter, 0)]
    [InlineData(ScenarioId.Starter, 1)]
    [InlineData(ScenarioId.Starter, 3)]
    [InlineData(ScenarioId.DPending, 0)]
    [InlineData(ScenarioId.DPending, 1)]
    [InlineData(ScenarioId.DPending, 3)]
    public void ReplayRoundTripRetainsCursorRedoAndReset(ScenarioId scenario, int cursor)
    {
        var session = new CombatSession(scenario, ulong.MaxValue);
        var states = new List<CombatState> { session.CloneState() };
        for (int i = 0; i < 3; i++)
        {
            Assert.True(session.TryApply(session.GetView().Actions[^1].Action));
            states.Add(session.CloneState());
        }
        session.TryNavigateHistory(cursor);
        var document = session.CaptureReplay();
        string json = CombatReplayJson.Serialize(document);
        var restored = new CombatSession();
        long revision = restored.Revision;
        restored.LoadReplay(CombatReplayJson.Deserialize(json));
        Assert.Equal(revision + 1, restored.Revision);
        Assert.Equal(scenario, restored.Scenario);
        Assert.Equal(ulong.MaxValue, restored.Seed);
        Assert.Equal(cursor, restored.HistoryPosition);
        Assert.Equal(3, restored.HistoryCount);
        Assert.Equal(session.GetHistory().ToArray(), restored.GetHistory().ToArray());
        Equal(states[cursor], restored.CloneState());
        Assert.Equal(json, CombatReplayJson.Serialize(restored.CaptureReplay()));
        for (int i = cursor + 1; i <= 3; i++)
        {
            Assert.True(restored.TryRedo());
            Equal(states[i], restored.CloneState());
        }
        restored.Reset();
        Equal(states[0], restored.CloneState());
        Assert.Empty(restored.GetHistory());
    }

    [Fact]
    public void RetainedWindowIsBoundedAndExportsFromTrimmedOrigin()
    {
        var session = Lab([new(CardId.UnplayableStatus)], hp: 100_000, enemyHp: 100_000);
        var original = session.CloneState();
        var origin = original;
        for (int i = 0; i < CombatSession.HistoryCapacity + 4; i++)
        {
            Assert.True(session.TryApply(new(ActionType.EndTurn)));
            if (i == 3) origin = session.CloneState();
        }
        var final = session.CloneState();
        Assert.Equal(CombatSession.HistoryCapacity, session.HistoryCount);
        Assert.Equal(4L, session.HistoryOmittedPrefix);
        Assert.Equal(5L, session.GetHistory()[0].Number);
        Assert.True(session.TryNavigateHistory(0));
        Equal(origin, session.CloneState());
        Assert.False(session.TryUndo());
        var restored = new CombatSession();
        restored.LoadReplay(CombatReplayJson.Deserialize(CombatReplayJson.Serialize(session.CaptureReplay())));
        Assert.Equal(4L, restored.HistoryOmittedPrefix);
        Equal(origin, restored.CloneState());
        Assert.True(restored.TryNavigateHistory(CombatSession.HistoryCapacity));
        Equal(final, restored.CloneState());
        restored.Reset();
        Equal(original, restored.CloneState());
        Assert.Equal(0L, restored.HistoryOmittedPrefix);
    }

    [Theory]
    [InlineData(CombatSearchMode.InformationVisits, false)]
    [InlineData(CombatSearchMode.PimcWorldMean, false)]
    [InlineData(CombatSearchMode.PerfectIncumbent, false)]
    [InlineData(CombatSearchMode.InformationVisits, true)]
    [InlineData(CombatSearchMode.PimcWorldMean, true)]
    [InlineData(CombatSearchMode.PerfectIncumbent, true)]
    public void SearchAndAutoCommitsRecordExactlyOneDecisionAndSettings(CombatSearchMode mode, bool automatic)
    {
        var session = Lab([new(CardId.Strike)], hp: 6, enemyHp: 6);
        var options = SearchOptions(mode);
        CombatSearchReport report;
        if (automatic)
        {
            var auto = new CombatAutoRun(session, new CombatAutoOptions
            {
                Search = options, Mode = CombatAutoMode.OneAction, TotalTimeLimitMilliseconds = 0
            });
            report = auto.PrepareNext()!.Run();
            Assert.NotNull(auto.Accept(report));
        }
        else
        {
            report = session.PrepareSearch(options).Run();
            Assert.Empty(session.GetHistory());
            Assert.True(session.TryApplyRecommendation(report));
        }
        var row = Assert.Single(session.GetHistory());
        Assert.Equal(automatic ? CombatActionOrigin.Automatic : CombatActionOrigin.Recommendation, row.Decision.Origin);
        Assert.Equal(report.Recommendation, row.Decision.Action);
        Assert.Equal(mode, row.Decision.Search!.Mode);
        Assert.Equal(ulong.MaxValue, row.Decision.Search.Seed);
        Assert.Equal(options.Iterations, row.Decision.Search.Iterations);
        Assert.Equal(options.MaxActions, row.Decision.Search.MaxActions);
        Assert.Equal(report.UsedVisitsFallback, row.Decision.Search.UsedVisitsFallback);
        Assert.Equal(CombatOutcome.Victory, session.Outcome);
        var restored = new CombatSession();
        restored.LoadReplay(CombatReplayJson.Deserialize(CombatReplayJson.Serialize(session.CaptureReplay())));
        Equal(session.CloneState(), restored.CloneState());
        Assert.Equal(row, Assert.Single(restored.GetHistory()));
        Assert.True(restored.TryUndo());
        Assert.True(restored.TryRedo());
        Assert.Equal(row, Assert.Single(restored.GetHistory()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReturningToIdenticalWorldStillInvalidatesOldSearch(bool navigate)
    {
        var session = new CombatSession();
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var before = session.CloneState();
        var report = session.PrepareSearch(SearchOptions()).Run();
        long revision = session.Revision;
        if (navigate)
        {
            Assert.True(session.TryNavigateHistory(0));
            Assert.True(session.TryNavigateHistory(1));
        }
        else
        {
            Assert.True(session.TryUndo());
            Assert.True(session.TryRedo());
        }
        Equal(before, session.CloneState());
        Assert.Equal(revision + 2, session.Revision);
        Assert.False(session.IsCurrent(report));
        Assert.False(session.TryApplyRecommendation(report));
        Assert.Equal(1, session.HistoryCount);
    }

    [Fact]
    public void UndoDuringAutoSearchStopsWithoutLateAction()
    {
        var session = Lab([new(CardId.UnplayableStatus)]);
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var run = new CombatAutoRun(session, new CombatAutoOptions
        {
            Mode = CombatAutoMode.UntilCombatEnd, TotalTimeLimitMilliseconds = 0, Search = SearchOptions()
        });
        var report = run.PrepareNext()!.Run();
        Assert.True(session.TryUndo());
        var current = session.CloneState();
        Assert.Null(run.Accept(report));
        Assert.Equal(CombatAutoStopReason.StateChanged, run.StopReason);
        Assert.Equal(0, run.CommittedDecisions);
        Assert.True(session.CanRedo);
        Equal(current, session.CloneState());
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("scenario")]
    [InlineData("custom")]
    [InlineData("snapshot")]
    public void ReplacingCombatClearsTimelineAndRedo(string type)
    {
        var session = new CombatSession();
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        Assert.True(session.TryUndo());
        var before = session.CloneState();
        switch (type)
        {
            case "reset": session.Reset(); break;
            case "scenario": session.Load(ScenarioId.A, 50); break;
            case "custom": session.Load(ScenarioCatalog.CreateEditable(ScenarioId.A, 50)); break;
            case "snapshot":
                session.LoadSnapshot(session.CaptureSnapshot());
                Equal(before, session.CloneState());
                break;
        }
        Assert.Empty(session.GetHistory());
        Assert.False(session.CanUndo);
        Assert.False(session.CanRedo);
        Assert.Equal(0, session.HistoryPosition);
    }

    [Fact]
    public void SnapshotAndReplayAreDetachedAndInvalidChangesDoNotRemoveRedo()
    {
        var session = Lab([new(CardId.BurningPact), new(CardId.Strike)]);
        Assert.True(session.TryApply(Card(session, "Burning Pact")));
        Assert.True(session.TryUndo());
        var original = session.CloneState();
        var replay = session.CaptureReplay();
        replay.Start.Current.Entities[0] = default;
        replay.Start.InitialScenario!.Deck[0] = new(CardId.Bash);
        replay.Decisions[0] = new() { Action = new(ActionType.EndTurn), Origin = CombatActionOrigin.Manual, Search = null };
        var snapshot = session.CaptureSnapshot();
        snapshot.Current.Entities[0] = default;
        var clone = session.CloneState();
        clone.Player.Energy = 99;
        var oldRows = session.GetHistory().ToArray();
        long rev = session.Revision;
        Assert.False(session.TryNavigateHistory(-1));
        Assert.False(session.TryNavigateHistory(2));
        Assert.False(session.TryNavigateHistory(0));
        Assert.Throws<InvalidDataException>(() => session.LoadSnapshot(snapshot with { Format = "bad" }));
        Assert.Throws<InvalidDataException>(() => session.Load(session.GetInitialScenario() with { Deck = [] }));
        Assert.Equal(rev, session.Revision);
        Assert.Equal(oldRows, session.GetHistory().ToArray());
        Equal(original, session.CloneState());
        Assert.True(session.CanRedo);
    }

    [Theory]
    [InlineData("format")]
    [InlineData("schema")]
    [InlineData("ruleset")]
    [InlineData("negative-cursor")]
    [InlineData("large-cursor")]
    [InlineData("negative-prefix")]
    [InlineData("large-prefix")]
    [InlineData("large-array")]
    [InlineData("bad-action")]
    [InlineData("bad-origin")]
    [InlineData("missing-search")]
    [InlineData("null-decision")]
    [InlineData("bad-start")]
    public void MalformedReplayDoesNotReplaceAnyLiveStateIncludingRedo(string problem)
    {
        var session = new CombatSession();
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        Assert.True(session.TryUndo());
        var before = session.CloneState();
        var original = session.CaptureReplay();
        var decision = original.Decisions[0];
        var bad = problem switch
        {
            "format" => original with { Format = "bad" },
            "schema" => original with { SchemaVersion = 2 },
            "ruleset" => original with { Ruleset = "bad" },
            "negative-cursor" => original with { Cursor = -1 },
            "large-cursor" => original with { Cursor = 2 },
            "negative-prefix" => original with { OmittedPrefix = -1 },
            "large-prefix" => original with { OmittedPrefix = long.MaxValue },
            "large-array" => original with { Decisions = Enumerable.Repeat(decision, CombatSession.HistoryCapacity + 1).ToArray() },
            "bad-action" => original with { Decisions = [decision with { Action = new(ActionType.PlayCard, int.MaxValue) }] },
            "bad-origin" => original with { Decisions = [decision with { Origin = (CombatActionOrigin)99 }] },
            "missing-search" => original with { Decisions = [decision with { Origin = CombatActionOrigin.Automatic }] },
            "null-decision" => original with { Decisions = [null!] },
            "bad-start" => original with { Start = original.Start with { Format = "not snapshot" } },
            _ => throw new ArgumentOutOfRangeException(nameof(problem))
        };
        long revision = session.Revision;
        Assert.Throws<InvalidDataException>(() => session.LoadReplay(bad));
        Assert.Equal(revision, session.Revision);
        Assert.Equal(0, session.HistoryPosition);
        Assert.Equal(1, session.HistoryCount);
        Assert.True(session.CanRedo);
        Equal(before, session.CloneState());
        Assert.Equal(decision, session.GetHistory()[0].Decision);
    }

    [Theory]
    [InlineData("missing-action-field")]
    [InlineData("missing-search")]
    [InlineData("unknown-field")]
    [InlineData("duplicate")]
    [InlineData("numeric-enum")]
    public void ReplayJsonStrictTransportRejectsMalformedJson(string problem)
    {
        var session = new CombatSession();
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        string json = CombatReplayJson.Serialize(session.CaptureReplay());
        var root = JsonNode.Parse(json)!.AsObject();
        var row = root["decisions"]![0]!.AsObject();
        switch (problem)
        {
            case "missing-action-field": row["action"]!.AsObject().Remove("targetId"); break;
            case "missing-search": row.Remove("search"); break;
            case "unknown-field": row["extra"] = true; break;
            case "duplicate":
                Assert.Throws<InvalidDataException>(() => CombatReplayJson.Deserialize(json.Insert(json.IndexOf('{') + 1, "\"cursor\":0,")));
                return;
            case "numeric-enum": row["origin"] = 0; break;
        }
        Assert.Throws<InvalidDataException>(() => CombatReplayJson.Deserialize(root.ToJsonString()));
    }

    [Fact]
    public void ReplaySaveFileValidatesBeforeOverwriting()
    {
        var session = new CombatSession(ScenarioId.DPending, 50);
        Assert.True(session.TryApply(session.GetView().Actions[0].Action));
        var document = session.CaptureReplay();
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.replay.json");
        try
        {
            CombatReplayJson.SaveFile(path, document);
            var contents = File.ReadAllText(path);
            Assert.Throws<InvalidDataException>(() => CombatReplayJson.SaveFile(path, document with { Cursor = -1 }));
            Assert.Equal(contents, File.ReadAllText(path));
            var restored = new CombatSession();
            restored.LoadReplay(CombatReplayJson.LoadFile(path));
            Equal(session.CloneState(), restored.CloneState());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void EmptyReplayFromNoninitialSnapshotPreservesSeparateReset()
    {
        var source = new CombatSession();
        var initial = source.CloneState();
        Assert.True(source.TryApply(new(ActionType.EndTurn)));
        var current = source.CloneState();
        var session = new CombatSession();
        session.LoadSnapshot(source.CaptureSnapshot());
        Assert.Empty(session.GetHistory());
        var restored = new CombatSession();
        restored.LoadReplay(CombatReplayJson.Deserialize(CombatReplayJson.Serialize(session.CaptureReplay())));
        Equal(current, restored.CloneState());
        Assert.Empty(restored.GetHistory());
        restored.Reset();
        Equal(initial, restored.CloneState());
    }
}
