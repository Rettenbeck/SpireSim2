using System.Text.Json.Serialization;
using SpireSim2.Core;

namespace SpireSim2.Workbench;

public enum CombatActionOrigin { Manual, Recommendation, Automatic }

/// <summary>Search provenance is explanatory only: replay applies recorded actions,
/// not search results recalculated under potentially different timing.</summary>
public sealed record CombatReplaySearch
{
    public required CombatSearchMode Mode { get; init; }
    public required int Iterations { get; init; }
    public required int Worlds { get; init; }
    public required int TimeLimitMilliseconds { get; init; }
    public required int RolloutWeight { get; init; }
    [JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)]
    public required ulong Seed { get; init; }
    public required bool AllowVisitsFallback { get; init; }
    public required long MaxActions { get; init; }
    public required int MaxTrajectoryActions { get; init; }
    public required bool UsedVisitsFallback { get; init; }

    internal static CombatReplaySearch From(CombatSearchReport report) => new()
    {
        Mode = report.Options.Mode,
        Iterations = report.Options.Iterations,
        Worlds = report.Options.Worlds,
        TimeLimitMilliseconds = report.Options.TimeLimitMilliseconds,
        RolloutWeight = report.Options.RolloutWeight,
        Seed = report.Options.Seed,
        AllowVisitsFallback = report.Options.AllowVisitsFallback,
        MaxActions = report.Options.MaxActions,
        MaxTrajectoryActions = report.Options.MaxTrajectoryActions,
        UsedVisitsFallback = report.UsedVisitsFallback
    };

    internal void Validate()
    {
        new CombatSearchOptions
        {
            Mode = Mode, Iterations = Iterations, Worlds = Worlds,
            TimeLimitMilliseconds = TimeLimitMilliseconds, RolloutWeight = RolloutWeight,
            Seed = Seed, AllowVisitsFallback = AllowVisitsFallback, MaxActions = MaxActions,
            MaxTrajectoryActions = MaxTrajectoryActions
        }.Validate();
        if (UsedVisitsFallback && !AllowVisitsFallback)
            throw new InvalidDataException("Replay fallback requires explicit opt-in.");
    }
}

public sealed record CombatReplayDecision
{
    public required CombatAction Action { get; init; }
    public required CombatActionOrigin Origin { get; init; }
    public required CombatReplaySearch? Search { get; init; }

    internal void Validate()
    {
        if (!Enum.IsDefined(Origin) || !Enum.IsDefined(Action.Type))
            throw new InvalidDataException("Unknown replay decision origin or action type.");
        if ((Origin == CombatActionOrigin.Manual) != (Search is null))
            throw new InvalidDataException("Replay search metadata must match decision origin.");
        Search?.Validate();
    }
}

/// <summary>Detached view of a retained timeline decision. Position is relative
/// to the retained origin; Number includes pruned prefix decisions.</summary>
public sealed record CombatHistoryRow(int Position, long Number, bool Applied, int Turn,
    string Label, CombatReplayDecision Decision, int HpBefore, int HpAfter, CombatOutcome Outcome)
{
    public string Display => $"{(Applied ? "✓" : "↪")} {Number}. T{Turn}: {Label} · HP {HpBefore}→{HpAfter}" +
        (Decision.Search is null ? "" : $" · {Decision.Origin}: {Decision.Search.Mode}" +
            (Decision.Search.UsedVisitsFallback ? " (fallback)" : "")) +
        (Outcome == CombatOutcome.Ongoing ? "" : $" · {Outcome}");
}

/// <summary>Two adjacent entries share the same boundary world. Worlds are
/// privately owned by CombatSession and are never mutated after publication.</summary>
internal sealed record CombatHistoryEntry(CombatState Before, CombatState After,
    string Label, CombatReplayDecision Decision, CombatStatisticsAccumulator Statistics);
