using System.Text.Json.Serialization;
using SpireSim2.Core;

namespace SpireSim2.Workbench;

/// <summary>Versioned, privileged session checkpoint. The recipe is metadata,
/// never used to reconstruct the current or Reset world.</summary>
public sealed record CombatSnapshotDocument
{
    public const string CurrentFormat = "SpireSim2.combat";
    public const int CurrentSchemaVersion = 1;
    public const string CurrentRuleset = ScenarioDefinition.CurrentRuleset;

    [JsonRequired] public string Format { get; init; } = CurrentFormat;
    [JsonRequired] public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    [JsonRequired] public string Ruleset { get; init; } = CurrentRuleset;
    public required ScenarioId Scenario { get; init; }
    [JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)]
    public required ulong Seed { get; init; }
    public required ScenarioDefinition? InitialScenario { get; init; }
    public required CombatSnapshot Initial { get; init; }
    public required CombatSnapshot Current { get; init; }
}
