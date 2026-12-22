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
    private CombatState state;
    private CombatState initial;
    private ScenarioDefinition? customScenario;
    private readonly object sessionKey = new();
    public long Revision { get; private set; }
    public int Turn => state.Turn;
    public CombatOutcome Outcome => state.Outcome;
    public ScenarioId Scenario { get; private set; }
    public ulong Seed { get; private set; }
    public string ScenarioName => customScenario?.Name ?? Scenario.ToString();
    public bool CanExportScenario => Scenario != ScenarioId.DPending;

    public CombatSession(ScenarioId scenario = ScenarioId.Starter, ulong seed = 42)
    {
        simulator = new CombatSimulator(data);
        initial = ScenarioCatalog.CreateStarted(simulator, scenario, seed);
        state = initial.Clone();
        Scenario = scenario;
        Seed = seed;
    }

    public void Load(ScenarioId scenario, ulong seed)
    {
        var next = ScenarioCatalog.CreateStarted(simulator, scenario, seed);
        var working = next.Clone();
        initial = next;
        state = working;
        Scenario = scenario;
        Seed = seed;
        customScenario = null;
        Revision++;
    }

    public void Load(ScenarioDefinition scenario)
    {
        // Validate and build before committing ANY state or metadata. Keep a
        // detached initial recipe in addition to the exact started snapshot.
        ScenarioBuilder.Validate(scenario);
        var definition = scenario.DetachedCopy();
        var next = ScenarioBuilder.CreateStarted(simulator, definition);
        var working = next.Clone();
        initial = next;
        state = working;
        customScenario = definition;
        Scenario = ScenarioId.Custom;
        Seed = definition.Seed;
        Revision++;
    }

    public ScenarioDefinition GetInitialScenario() =>
        customScenario?.DetachedCopy() ??
        (CanExportScenario ? ScenarioCatalog.CreateEditable(Scenario, Seed) :
            throw new InvalidOperationException("DPending is a suspended combat, not an editable initial scenario."));

    public CombatSnapshotDocument CaptureSnapshot() => new()
    {
        Scenario = Scenario, Seed = Seed, InitialScenario = customScenario?.DetachedCopy(),
        Initial = initial.CaptureSnapshot(), Current = state.CaptureSnapshot()
    };

    public void LoadSnapshot(CombatSnapshotDocument document)
    {
        // Both worlds and detached metadata must validate before committing.
        // Do not call StartCombat or regenerate a recipe/seed.
        var (reset, working, recipe) = CombatSnapshotJson.Restore(document, data);
        initial = reset;
        state = working;
        customScenario = recipe;
        Scenario = document.Scenario;
        Seed = document.Seed;
        Revision++;
    }

    public void Reset()
    {
        state = initial.Clone();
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
    public bool TryApplyRecommendation(CombatSearchReport report) =>
        IsCurrent(report) && !report.Cancelled && report.Recommendation is CombatAction action && TryApply(action);

    // Detached world for tests and future privileged diagnostics; never hand it
    // directly to a restricted policy without constructing an observation.
    public CombatState CloneState() => state.Clone();

    public bool TryApply(CombatAction action)
    {
        if (!simulator.IsLegal(state, action)) return false;
        // Human interaction is infrequent. Keep a failed/throwing effect chain
        // from leaving the displayed session half-mutated.
        var next = state.Clone();
        simulator.ApplyAction(next, action);
        state = next;
        Revision++;
        return true;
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
