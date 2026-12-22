using SpireSim2.Core;
using SpireSim2.GameData;
using System.Globalization;

namespace SpireSim2.Workbench;

public sealed record CardView(int Id, string Name, string Type, string PrintedCost,
    string Detail, bool CanPlay);
public sealed record EnemyView(int Id, string Name, int Hp, int MaxHp, int Block,
    int BaseAttack, string Detail);
public sealed record PlayerView(int Hp, int MaxHp, int Energy, int Block, int Strength,
    int Dexterity, int Stars, string Detail);
public sealed record ActionView(CombatAction Action, string Label);
public sealed record ZoneView(PileType Pile, string Label, IReadOnlyList<CardView> Cards);
public sealed record CombatView(ScenarioId Scenario, ulong Seed, int Turn, CombatOutcome Outcome,
    PendingDecision Pending, int QueuedEffects, PlayerView Player, IReadOnlyList<EnemyView> Enemies,
    IReadOnlyList<CardView> Hand, IReadOnlyList<ZoneView> Zones, IReadOnlyList<ActionView> Actions,
    string DecisionText);

/// <summary>
/// UI-only state owner. All mutation uses the existing simulator; presentation values
/// are detached from internal buffers. Call from one thread. Never use as a search hot path.
/// </summary>
public sealed class CombatSession
{
    private readonly SpireSim2.Core.GameData data = StarterData.Create();
    private readonly CombatSimulator simulator;
    private readonly CombatStatisticsRecorder statistics = new();
    private CombatStatisticsAccumulator initialStatistics;
    private CombatStatisticsAccumulator statisticsPrefix;

    private CombatState StartWithStatistics(Func<CombatState> factory, out CombatStatisticsAccumulator opening)
    {
        var started = statistics.Capture(factory, out opening);
        opening.MarkOpening(started);
        return started;
    }

    public CombatStatisticsView GetStatistics()
    {
        var aggregate = statisticsPrefix.Copy();
        for (int i = 0; i < HistoryPosition; ++i) aggregate.Merge(history[i].Statistics);
        return aggregate.View(state);
    }
    private CombatState state;
    private CombatState initial;
    private ScenarioDefinition? customScenario;
    private readonly object sessionKey = new();
    public const int HistoryCapacity = 256;
    internal const long MaxOmittedPrefix = long.MaxValue - HistoryCapacity;
    private List<CombatHistoryEntry> history = new(HistoryCapacity + 1);
    public int HistoryPosition { get; private set; }
    public int HistoryCount => history.Count;
    public long HistoryOmittedPrefix { get; private set; }
    public bool CanUndo => HistoryPosition > 0;
    public bool CanRedo => HistoryPosition < history.Count;

    private void ClearHistory()
    {
        history.Clear();
        HistoryPosition = 0;
        HistoryOmittedPrefix = 0;
    }
    public long Revision { get; private set; }
    public int Turn => state.Turn;
    public CombatOutcome Outcome => state.Outcome;
    public ScenarioId Scenario { get; private set; }
    public ulong Seed { get; private set; }
    public string ScenarioName => customScenario?.Name ?? Scenario.ToString();
    public bool CanExportScenario => Scenario != ScenarioId.DPending;

    public CombatSession(ScenarioId scenario = ScenarioId.Starter, ulong seed = 42)
    {
        simulator = new CombatSimulator(data, statistics);
        initial = StartWithStatistics(() => ScenarioCatalog.CreateStarted(simulator, scenario, seed), out initialStatistics);
        statisticsPrefix = initialStatistics.Copy();
        state = initial.Clone();
        Scenario = scenario;
        Seed = seed;
    }

    public void Load(ScenarioId scenario, ulong seed)
    {
        var next = StartWithStatistics(() => ScenarioCatalog.CreateStarted(simulator, scenario, seed), out var opening);
        var working = next.Clone();
        initialStatistics = opening;
        statisticsPrefix = opening.Copy();
        initial = next;
        state = working;
        Scenario = scenario;
        Seed = seed;
        customScenario = null;
        ClearHistory();
        Revision++;
    }

    public void Load(ScenarioDefinition scenario)
    {
        // Validate and build before committing ANY state or metadata. Keep a
        // detached initial recipe in addition to the exact started snapshot.
        ScenarioBuilder.Validate(scenario);
        var definition = scenario.DetachedCopy();
        var next = StartWithStatistics(() => ScenarioBuilder.CreateStarted(simulator, definition), out var opening);
        var working = next.Clone();
        initialStatistics = opening;
        statisticsPrefix = opening.Copy();
        initial = next;
        state = working;
        customScenario = definition;
        Scenario = ScenarioId.Custom;
        Seed = definition.Seed;
        ClearHistory();
        Revision++;
    }

    public ScenarioDefinition GetInitialScenario() =>
        customScenario?.DetachedCopy() ??
        (CanExportScenario ? ScenarioCatalog.CreateEditable(Scenario, Seed) :
            throw new InvalidOperationException("DPending is a suspended combat, not an editable initial scenario."));

    public CombatSnapshotDocument CaptureSnapshot() => CaptureBoundary(state);

    private CombatSnapshotDocument CaptureBoundary(CombatState current) => new()
    {
        Scenario = Scenario, Seed = Seed, InitialScenario = customScenario?.DetachedCopy(),
        Initial = initial.CaptureSnapshot(), Current = current.CaptureSnapshot()
    };

    public void LoadSnapshot(CombatSnapshotDocument document)
    {
        // Both worlds and detached metadata must validate before committing.
        // Do not call StartCombat or regenerate a recipe/seed.
        var (reset, working, recipe) = CombatSnapshotJson.Restore(document, data);
        initialStatistics = CombatStatisticsAccumulator.AtCheckpoint(reset);
        statisticsPrefix = CombatStatisticsAccumulator.AtCheckpoint(working);
        initial = reset;
        state = working;
        customScenario = recipe;
        Scenario = document.Scenario;
        Seed = document.Seed;
        ClearHistory();
        Revision++;
    }

    public void Reset()
    {
        state = initial.Clone();
        statisticsPrefix = initialStatistics.Copy();
        ClearHistory();
        Revision++;
    }

    /// <summary>Capture on the session-owning thread; Run may run on a worker.
    /// No worker can access this session or mutate its state.</summary>
    public PreparedCombatSearch PrepareSearch(CombatSearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        if (state.Outcome != CombatOutcome.Ongoing)
            throw new InvalidOperationException("Combat is over.");
        var actions = new CombatAction[simulator.GetLegalActions(state, Span<CombatAction>.Empty)];
        simulator.GetLegalActions(state, actions);
        if (actions.Length == 0) throw new InvalidOperationException("No legal actions at this decision.");
        return new PreparedCombatSearch(data, state, sessionKey, Revision, options,
            actions.Select(a => new ActionView(a, ActionLabel(a))).ToArray());
    }

    public bool IsCurrent(CombatSearchReport report) =>
        ReferenceEquals(report.SessionKey, sessionKey) && report.Revision == Revision;

    /// <summary>Only a result belonging to this exact session revision may be
    /// applied. Revalidate legality through the normal transactional path.</summary>
    public bool TryApplyRecommendation(CombatSearchReport report) => TryApplyRecommendation(report, false);

    internal bool TryApplyRecommendation(CombatSearchReport report, bool automatic) =>
        IsCurrent(report) && !report.Cancelled && report.Recommendation is CombatAction action &&
        TryApplyRecorded(new CombatReplayDecision
        {
            Action = action, Origin = automatic ? CombatActionOrigin.Automatic : CombatActionOrigin.Recommendation,
            Search = CombatReplaySearch.From(report)
        });

    // Detached world for tests and future privileged diagnostics; never hand it
    // directly to a restricted policy without constructing an observation.
    public CombatState CloneState() => state.Clone();

    public bool TryApply(CombatAction action) => TryApplyRecorded(new CombatReplayDecision
    {
        Action = action, Origin = CombatActionOrigin.Manual, Search = null
    });

    private bool TryApplyRecorded(CombatReplayDecision decision)
    {
        var action = decision.Action;
        if (!simulator.IsLegal(state, action)) return false;
        if (HistoryPosition == HistoryCapacity && HistoryOmittedPrefix == MaxOmittedPrefix)
            throw new InvalidOperationException("Replay decision numbering limit reached. Reset or load a checkpoint.");
        string label = ActionLabel(action);
        // Human interaction is infrequent. Keep a failed/throwing effect chain
        // from leaving the displayed session half-mutated.
        var next = state.Clone();
        statistics.Capture(() => { simulator.ApplyAction(next, action); return next; }, out var delta);
        delta.RecordedDecisions = 1;
        var entry = new CombatHistoryEntry(state, next, label, decision, delta);
        // Only a successfully resolved decision truncates a redo suffix.
        if (HistoryPosition < history.Count)
            history.RemoveRange(HistoryPosition, history.Count - HistoryPosition);
        history.Add(entry);
        if (history.Count > HistoryCapacity)
        {
            statisticsPrefix.Merge(history[0].Statistics);
            history.RemoveAt(0);
            HistoryOmittedPrefix++;
        }
        HistoryPosition = history.Count;
        state = next;
        Revision++;
        return true;
    }

    public IReadOnlyList<CombatHistoryRow> GetHistory() =>
        Array.AsReadOnly(history.Select((entry, i) => new CombatHistoryRow(
            i + 1, HistoryOmittedPrefix + i + 1, i < HistoryPosition, entry.Before.Turn,
            entry.Label, entry.Decision, entry.Before.Creature(entry.Before.PlayerId).Hp,
            entry.After.Creature(entry.After.PlayerId).Hp, entry.After.Outcome)).ToArray());

    public bool TryUndo() => CanUndo && TryNavigateHistory(HistoryPosition - 1);
    public bool TryRedo() => CanRedo && TryNavigateHistory(HistoryPosition + 1);

    /// <summary>Restore a retained exact boundary, including RNG and suspended
    /// effects. No search/re-simulation. Revision always advances on navigation.</summary>
    public bool TryNavigateHistory(int position)
    {
        if (position < 0 || position > history.Count || position == HistoryPosition) return false;
        state = position == 0 ? history[0].Before : history[position - 1].After;
        HistoryPosition = position;
        Revision++;
        return true;
    }

    public CombatReplayDocument CaptureReplay() => new()
    {
        Start = CaptureBoundary(history.Count == 0 ? state : history[0].Before),
        OmittedPrefix = HistoryOmittedPrefix, Cursor = HistoryPosition,
        Decisions = history.Select(entry => entry.Decision).ToArray()
    };

    public void LoadReplay(CombatReplayDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.ValidateHeader();
        // Reconstruct ALL decisions in a detached session first, even the redo
        // suffix beyond Cursor. Failure leaves the existing session untouched.
        var detached = new CombatSession();
        detached.LoadSnapshot(document.Start);
        foreach (var decision in document.Decisions)
        {
            if (!detached.TryApplyRecorded(decision))
                throw new InvalidDataException($"Illegal replay decision {detached.HistoryCount + 1}.");
        }
        detached.TryNavigateHistory(document.Cursor);
        // Immutable metadata and privately owned worlds can now transfer.
        initial = detached.initial;
        state = detached.state;
        customScenario = detached.customScenario;
        Scenario = detached.Scenario;
        Seed = detached.Seed;
        history = detached.history;
        initialStatistics = detached.initialStatistics;
        statisticsPrefix = detached.statisticsPrefix;
        HistoryPosition = detached.HistoryPosition;
        HistoryOmittedPrefix = document.OmittedPrefix;
        Revision++;
    }

    public CombatView GetView(bool revealDrawOrder = false)
    {
        var actions = new CombatAction[simulator.GetLegalActions(state, Span<CombatAction>.Empty)];
        int count = simulator.GetLegalActions(state, actions);
        if (count != actions.Length) throw new InvalidOperationException("Legal action count changed.");
        var playable = actions.Where(a => a.Type == ActionType.PlayCard).Select(a => a.CardId).ToHashSet();
        CardView Card(int id)
        {
            var def = simulator.GetCardDefinition(state, id);
            string cost = def.XCost ? "X" : def.EnergyCost.ToString(CultureInfo.InvariantCulture);
            if (def.XCostStars || def.StarCost > 0) cost += def.XCostStars ? " + X stars" : $" + {def.StarCost} stars";
            var flags = new List<string>();
            if (def.Exhaust) flags.Add("Exhaust");
            if (def.Retain) flags.Add("Retain");
            if (def.Innate) flags.Add("Innate");
            foreach (var effect in def.Effects)
                flags.Add($"{DisplayNames.Humanize(effect.Type.ToString())} ({effect.Value}, {effect.SecondaryValue})");
            string attributes = AttributesOf(id);
            if (attributes.Length > 0) flags.Add(attributes);
            return new(id, CardName(id), def.Type.ToString(), cost, string.Join(" · ", flags), playable.Contains(id));
        }

        var player = state.Creature(state.PlayerId);
        var playerView = new PlayerView(player.Hp, player.MaxHp, state.Player.Energy, player.Block,
            player.Strength, state.Player.Dexterity, state.Player.Stars, CreatureDetails(state.PlayerId, player));
        var enemies = new List<EnemyView>();
        foreach (int id in state.EnemyIds)
        {
            var creature = state.Creature(id);
            if (creature.Hp <= 0) continue;
            enemies.Add(new(id, EnemyName(id), creature.Hp, creature.MaxHp, creature.Block,
                data.Enemy(state.GetEntity(id).DefinitionId).AttackDamage, CreatureDetails(id, creature)));
        }

        var zones = new List<ZoneView>();
        foreach (var pile in new[] { PileType.Draw, PileType.Discard, PileType.Exhaust, PileType.Play, PileType.None })
        {
            int[] ids = pile == PileType.None
                ? Enumerable.Range(0, state.EntityCount)
                    .Where(id => state.IsAlive(id) && state.GetEntity(id).Type == EntityType.Card && state.Card(id).Pile == PileType.None).ToArray()
                : state.Pile(pile).ToArray();
            var cards = ids.Select(Card);
            if (pile == PileType.Draw)
                cards = revealDrawOrder ? cards.Reverse() : cards.OrderBy(c => c.Name, StringComparer.Ordinal).ThenBy(c => c.Id);
            string label = pile switch
            {
                PileType.Draw => revealDrawOrder ? "Draw (top first; debug)" : "Draw (unordered)",
                PileType.None => "Outside piles",
                _ => pile.ToString()
            };
            zones.Add(new(pile, $"{label} ({ids.Length})", cards.ToArray()));
        }

        var pending = state.PendingDecision;
        string decision = state.Outcome != CombatOutcome.Ongoing
            ? state.Outcome.ToString()
            : pending.Type == DecisionType.None
                ? "Choose a legal action."
                : pending.Upgrade
                    ? $"Upgrade: select from {pending.SourcePile} ({pending.Remaining} remaining)."
                    : $"Select from {pending.SourcePile} → {pending.DestinationPile} ({pending.Remaining} remaining).";
        if (state.Outcome == CombatOutcome.Ongoing && pending.Type != DecisionType.None && pending.Optional)
            decision += " Finish Selection is allowed.";
        return new(Scenario, Seed, state.Turn, state.Outcome, pending, state.EffectCount,
            playerView, enemies.ToArray(), state.Pile(PileType.Hand).ToArray().Select(Card).ToArray(),
            zones.ToArray(), actions.Select(a => new ActionView(a, ActionLabel(a))).ToArray(), decision);
    }

    private string CardName(int id)
    {
        var definition = simulator.GetCardDefinition(state, id);
        return $"{DisplayNames.Card(definition.Id)}{(state.Card(id).Upgraded ? "+" : "")}";
    }

    private static string EnemyName(int id) => $"Test enemy #{id}";
    private string ActionLabel(CombatAction action) => action.Type switch
    {
        ActionType.EndTurn => "End turn",
        ActionType.FinishSelection => "Finish selection",
        ActionType.SelectCard => $"Select {CardName(action.CardId)} [#{action.CardId}]",
        ActionType.PlayCard => $"Play {CardName(action.CardId)} [#{action.CardId}]" +
            (action.TargetId == CombatState.InvalidEntityId ? "" : $" → {EnemyName(action.TargetId)}"),
        _ => throw new InvalidOperationException($"Unknown action {action.Type}")
    };

    private string AttributesOf(int id)
    {
        var items = new List<string>();
        foreach (var type in Enum.GetValues<AttributeType>())
            if (type != AttributeType.None && state.Attributes(id).Exists(type))
                items.Add($"{type}={state.Attributes(id).GetOrDefault(type)}");
        return string.Join(" · ", items);
    }

    private string CreatureDetails(int id, CreatureState creature)
    {
        var items = new List<string>();
        if (id != state.PlayerId && creature.Strength != 0) items.Add($"Strength {creature.Strength}");
        if (creature.Weak != 0) items.Add($"Weak {creature.Weak}");
        if (creature.Vulnerable != 0) items.Add($"Vulnerable {creature.Vulnerable}");
        string attributes = AttributesOf(id);
        if (attributes.Length > 0) items.Add(attributes);
        for (int i = 0; i < state.EntityCount; i++)
        {
            if (!state.IsAlive(i)) continue;
            var entity = state.GetEntity(i);
            if (entity.OwnerId != id || entity.Type is not (EntityType.Buff or EntityType.Relic or EntityType.Potion)) continue;
            string name = entity.Type switch
            {
                EntityType.Buff => DisplayNames.Humanize(((BuffId)entity.DefinitionId).ToString()),
                EntityType.Relic => DisplayNames.Humanize(((RelicId)entity.DefinitionId).ToString()),
                _ => $"Potion {entity.DefinitionId}"
            };
            items.Add($"{name} × {state.Owned(i).Amount}");
        }
        return items.Count == 0 ? "No active modifiers" : string.Join(" · ", items);
    }

}
