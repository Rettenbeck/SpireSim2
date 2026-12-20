using System.Text.Json.Serialization;
using SpireSim2.Core;
using SpireSim2.GameData;

namespace SpireSim2.Workbench;

// The scenario document is a recipe for a NEW combat, not a mutable-state dump.
// All contained records are immutable; arrays are copied at session ownership boundaries.
public sealed record ScenarioCard(CardId CardId, bool Upgraded = false);
public sealed record ScenarioBuff(BuffId BuffId, int Amount);
public sealed record ScenarioPlayer(int MaxHp, int Hp, int Strength = 0, int Dexterity = 0,
    int Weak = 0, int Vulnerable = 0, int Stars = 0, int? OpeningEnergy = null, int? OpeningBlock = null);
public sealed record ScenarioEnemy(int MaxHp, int Hp, int Strength = 0, int Block = 0,
    int Weak = 0, int Vulnerable = 0, int DefinitionId = 0);

public sealed record ScenarioDefinition
{
    public const string CurrentFormat = "SpireSim2.scenario";
    public const int CurrentSchemaVersion = 1;
    public const string CurrentRuleset = "SpireSim2-Ironclad-6.3b.3";

    [JsonRequired] public string Format { get; init; } = CurrentFormat;
    [JsonRequired] public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    [JsonRequired] public string Ruleset { get; init; } = CurrentRuleset;
    public required string Name { get; init; }
    // Preserve all 64 bits for consumers that represent JSON numbers as doubles.
    [JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)]
    public required ulong Seed { get; init; }
    public required bool ShuffleDeck { get; init; }
    public required ScenarioPlayer Player { get; init; }
    public required ScenarioEnemy[] Enemies { get; init; }
    public required ScenarioCard[] Deck { get; init; }
    public required ScenarioBuff[] StartingBuffs { get; init; }

    internal ScenarioDefinition DetachedCopy() => this with
    {
        Enemies = (ScenarioEnemy[])Enemies.Clone(),
        Deck = (ScenarioCard[])Deck.Clone(),
        StartingBuffs = (ScenarioBuff[])StartingBuffs.Clone()
    };
}

/// <summary>Validation and deterministic construction using only public engine APIs.</summary>
public static class ScenarioBuilder
{
    public const int MaxDeckSize = 500;
    public const int MaxEnemies = 16;
    public const int MaxHp = 100_000;
    public const int MaxModifier = 1_000;
    private static readonly SpireSim2.Core.GameData Data = StarterData.Create();

    // Generation pool intentionally omits the starter cards, Break and Corruption.
    // The last two laboratory entries are generated/synthetic, not reward cards.
    public static IReadOnlyList<CardId> AllowedCards { get; } = Array.AsReadOnly(
        Data.GenerationPool(0, false).ToArray()
            .Concat(new[] { CardId.Strike, CardId.Defend, CardId.Bash, CardId.Break, CardId.Corruption,
                CardId.GiantRock, CardId.UnplayableStatus })
            .Distinct().OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray());

    public static IReadOnlyList<BuffId> AllowedBuffs { get; } =
        Array.AsReadOnly(Enum.GetValues<BuffId>().OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray());

    public static void Validate(ScenarioDefinition scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        Require(scenario.Format == ScenarioDefinition.CurrentFormat, "Not a scenario document.");
        Require(scenario.SchemaVersion == ScenarioDefinition.CurrentSchemaVersion, "Unsupported scenario schema version.");
        Require(scenario.Ruleset == ScenarioDefinition.CurrentRuleset, "Unsupported scenario ruleset. Migration is required.");
        Require(!string.IsNullOrWhiteSpace(scenario.Name) && scenario.Name.Length <= 120, "Name must contain 1–120 characters.");
        var player = scenario.Player ?? throw new InvalidDataException("Player is required.");
        Hp(player.MaxHp, player.Hp, "Player");
        Signed(player.Strength, "Player strength");
        Signed(player.Dexterity, "Player dexterity");
        Nonnegative(player.Weak, "Player weak");
        Nonnegative(player.Vulnerable, "Player vulnerable");
        Nonnegative(player.Stars, "Player stars");
        if (player.OpeningEnergy is int energy) Nonnegative(energy, "Opening energy");
        if (player.OpeningBlock is int block) Nonnegative(block, "Opening block");

        Require(scenario.Enemies is not null && scenario.Enemies.Length is >= 1 and <= MaxEnemies,
            $"Add between 1 and {MaxEnemies} enemies.");
        foreach (var enemy in scenario.Enemies!)
        {
            Require(enemy is not null, "Null enemy.");
            Require(enemy!.DefinitionId == 0, "Only the fixed-attack test enemy (definition 0) is supported.");
            Hp(enemy.MaxHp, enemy.Hp, "Enemy");
            Signed(enemy.Strength, "Enemy strength");
            Nonnegative(enemy.Block, "Enemy block");
            Nonnegative(enemy.Weak, "Enemy weak");
            Nonnegative(enemy.Vulnerable, "Enemy vulnerable");
        }

        Require(scenario.Deck is not null && scenario.Deck.Length is >= 1 and <= MaxDeckSize,
            $"Add between 1 and {MaxDeckSize} cards.");
        foreach (var card in scenario.Deck!)
        {
            Require(card is not null && AllowedCards.Contains(card.CardId), $"Unsupported card: {card?.CardId}.");
            _ = Data.Card((int)card!.CardId, card.Upgraded);
        }

        Require(scenario.StartingBuffs is not null && scenario.StartingBuffs.Length <= AllowedBuffs.Count,
            "Starting buffs must be supplied (possibly empty), one entry per buff.");
        var seen = new HashSet<BuffId>();
        foreach (var buff in scenario.StartingBuffs!)
        {
            Require(buff is not null && AllowedBuffs.Contains(buff.BuffId), $"Unsupported starting buff: {buff?.BuffId}.");
            Require(seen.Add(buff!.BuffId), $"Duplicate buff {buff.BuffId}.");
            Require(buff.Amount is >= 1 and <= MaxModifier, $"Buff {buff.BuffId}: amount must be 1–{MaxModifier}.");
            if (Data.Buff((int)buff.BuffId).StackingMode == BuffStackingMode.Unique)
                Require(buff.Amount == 1, $"Buff {buff.BuffId} is unique; set amount to 1.");
        }
    }

    private static void Require(bool valid, string message)
    {
        if (!valid) throw new InvalidDataException(message);
    }

    private static void Hp(int max, int hp, string label) =>
        Require(max is >= 1 and <= MaxHp && hp >= 1 && hp <= max, $"{label}: require 1 ≤ HP ≤ Max HP ≤ {MaxHp}.");
    private static void Signed(int value, string label) =>
        Require(value is >= -MaxModifier and <= MaxModifier, $"{label}: must be between {-MaxModifier} and {MaxModifier}.");
    private static void Nonnegative(int value, string label) =>
        Require(value is >= 0 and <= MaxModifier, $"{label}: must be between 0 and {MaxModifier}.");

    public static CombatState CreateStarted(CombatSimulator simulator, ScenarioDefinition scenario)
    {
        ArgumentNullException.ThrowIfNull(simulator);
        Validate(scenario);
        var state = new CombatState(scenario.Seed);
        var p = scenario.Player;
        int playerId = state.CreateCreature(EntityType.Player, 0, p.MaxHp);
        state.Creature(playerId).Hp = p.Hp;
        state.Creature(playerId).Strength = p.Strength;
        state.Creature(playerId).Weak = p.Weak;
        state.Creature(playerId).Vulnerable = p.Vulnerable;
        state.Player.Dexterity = p.Dexterity;
        state.Player.Stars = p.Stars;
        foreach (var enemy in scenario.Enemies)
        {
            int id = state.CreateCreature(EntityType.Enemy, enemy.DefinitionId, enemy.MaxHp);
            state.Creature(id).Hp = enemy.Hp;
            state.Creature(id).Strength = enemy.Strength;
            state.Creature(id).Block = enemy.Block;
            state.Creature(id).Weak = enemy.Weak;
            state.Creature(id).Vulnerable = enemy.Vulnerable;
        }
        foreach (var card in scenario.Deck)
            state.CreateCard((int)card.CardId, PileType.Draw, card.Upgraded);

        // These are pre-existing, ordered buff entities before StartCombat,
        // not simulated applications of cards. StartCombat registers listeners.
        foreach (var buff in scenario.StartingBuffs)
            state.CreateOwned(EntityType.Buff, (int)buff.BuffId, playerId, buff.Amount);
        if (scenario.ShuffleDeck) state.ShuffleDrawPile();
        simulator.StartCombat(state);

        // Debug setup overrides after the opening turn resolves. They are NOT
        // changes to turn-start rules and never modify a suspended continuation.
        if (p.OpeningEnergy.HasValue || p.OpeningBlock.HasValue)
        {
            Require(state.Outcome == CombatOutcome.Ongoing && state.PendingDecision.Type == DecisionType.None
                && state.EffectCount == 0 && state.IsPlayerTurn,
                "Opening resource overrides require a normal, ongoing opening decision. Remove the overrides.");
            if (p.OpeningEnergy is int energy) state.Player.Energy = energy;
            if (p.OpeningBlock is int block) state.Creature(playerId).Block = block;
        }
        return state;
    }
}
