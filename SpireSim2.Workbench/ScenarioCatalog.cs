using SpireSim2.Core;
using SpireSim2.GameData;

namespace SpireSim2.Workbench;

public enum ScenarioId { Starter, A, B, C, D, DPending, Custom }

public sealed record ScenarioInfo(ScenarioId Id, string Label, string Description);

/// <summary>Fixed, synthetic test fixtures, not a reconstruction of actual game encounters.</summary>
public static class ScenarioCatalog
{
    public static IReadOnlyList<ScenarioInfo> All { get; } = Array.AsReadOnly(new[]
    {
        new ScenarioInfo(ScenarioId.Starter, "Starter – 1 × 40 HP", "10-card starter deck; one fixed-attack test enemy."),
        new ScenarioInfo(ScenarioId.A, "A – 1 × 40 HP", "12-card policy fixture, one test enemy."),
        new ScenarioInfo(ScenarioId.B, "B – 2 × 40 HP", "12-card policy fixture, two test enemies."),
        new ScenarioInfo(ScenarioId.C, "C – 3 × 30 HP", "12-card policy fixture, three test enemies."),
        new ScenarioInfo(ScenarioId.D, "D – 3 × 40 HP", "12-card policy fixture, three tougher test enemies."),
        new ScenarioInfo(ScenarioId.DPending, "D – Burning Pact selection", "Controlled pending choice: Burning Pact has already been played.")
    });

    // A pre-combat editor recipe. DPending is intentionally not representable
    // because it contains an already-executed action and a suspended continuation.
    public static ScenarioDefinition CreateEditable(ScenarioId scenario, ulong seed)
    {
        var (count, hp) = scenario switch
        {
            ScenarioId.Starter or ScenarioId.A => (1, 40),
            ScenarioId.B => (2, 40),
            ScenarioId.C => (3, 30),
            ScenarioId.D => (3, 40),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), "Not an editable initial scenario.")
        };
        CardId[] deck = scenario == ScenarioId.Starter
            ? [CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike,
                CardId.Defend, CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash]
            : PolicyDeck();
        return new()
        {
            Name = scenario.ToString(), Seed = seed, ShuffleDeck = true,
            Player = new(80, 80),
            Enemies = Enumerable.Range(0, count).Select(_ => new ScenarioEnemy(hp, hp)).ToArray(),
            Deck = deck.Select(id => new ScenarioCard(id)).ToArray(),
            StartingBuffs = []
        };
    }

    private static CardId[] PolicyDeck() =>
        [CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike,
        CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash, CardId.ShrugItOff,
        CardId.BurningPact, CardId.SwordBoomerang, CardId.FeelNoPain];

    // Replicate the fixed recipes in PolicyExperiment / RolloutStrategyExperiment /
    // InformationDiagnosticsExperiment without changing their historical benchmark code.
    public static CombatState CreateStarted(CombatSimulator simulator, ScenarioId scenario, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(simulator);
        if (scenario == ScenarioId.Starter)
        {
            var starter = StarterData.CreateScenario(seed);
            simulator.StartCombat(starter);
            return starter;
        }

        var (enemies, hp) = scenario switch
        {
            ScenarioId.A => (1, 40),
            ScenarioId.B => (2, 40),
            ScenarioId.C => (3, 30),
            ScenarioId.D or ScenarioId.DPending => (3, 40),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };
        var state = new CombatState(seed);
        state.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < enemies; i++)
            state.CreateCreature(EntityType.Enemy, 0, hp);

        int pact = -1;
        CardId[] deck = PolicyDeck();
        foreach (var definition in deck)
        {
            int id = state.CreateCard((int)definition, PileType.Draw);
            if (definition == CardId.BurningPact) pact = id;
        }
        state.ShuffleDrawPile();
        if (scenario == ScenarioId.DPending)
        {
            state.MoveCard(pact, PileType.None);
            state.MoveCard(pact, PileType.Draw);
        }
        simulator.StartCombat(state);
        if (scenario == ScenarioId.DPending)
        {
            simulator.ApplyAction(state, new(ActionType.PlayCard, pact));
            if (state.PendingDecision.Type != DecisionType.SelectCard)
                throw new InvalidOperationException("The controlled selection fixture did not suspend.");
        }
        return state;
    }
}
