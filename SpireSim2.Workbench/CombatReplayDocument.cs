using System.Text.Json.Serialization;
using SpireSim2.Core;

namespace SpireSim2.Workbench;

/// <summary>Versioned, privileged replay of a bounded retained decision timeline.
/// The start snapshot is exact and also preserves the original Reset checkpoint.
/// Future decisions after Cursor are retained for redo.</summary>
public sealed record CombatReplayDocument
{
    public const string CurrentFormat = "SpireSim2.replay";
    public const int CurrentSchemaVersion = 1;
    public const string CurrentRuleset = CombatSnapshotDocument.CurrentRuleset;

    [JsonRequired] public string Format { get; init; } = CurrentFormat;
    [JsonRequired] public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    [JsonRequired] public string Ruleset { get; init; } = CurrentRuleset;
    public required CombatSnapshotDocument Start { get; init; }
    public required long OmittedPrefix { get; init; }
    public required int Cursor { get; init; }
    public required CombatReplayDecision[] Decisions { get; init; }

    internal void ValidateHeader()
    {
        if (Format != CurrentFormat || SchemaVersion != CurrentSchemaVersion || Ruleset != CurrentRuleset)
            throw new InvalidDataException("Unsupported replay format, schema version or ruleset.");
        if (Start is null || Decisions is null || Decisions.Length > CombatSession.HistoryCapacity ||
            Cursor < 0 || Cursor > Decisions.Length ||
            OmittedPrefix < 0 || OmittedPrefix > CombatSession.MaxOmittedPrefix)
            throw new InvalidDataException("Invalid replay origin, timeline length, cursor or omitted prefix.");
        foreach (var decision in Decisions)
        {
            if (decision is null) throw new InvalidDataException("Replay decision is null.");
            try { decision.Validate(); }
            catch (ArgumentException ex) { throw new InvalidDataException("Invalid replay search settings.", ex); }
        }
    }
}
