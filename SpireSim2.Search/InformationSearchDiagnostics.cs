using SpireSim2.Core;

namespace SpireSim2.Search;

// Attempted work includes the final incomplete trajectory, if any.
// Node/edge visits count only completed backpropagations.
public sealed record InformationSearchDiagnostics(
    MctsResult Result, int Samples, long TreeActions, long RolloutActions, long KeyCalls,
    long KeyHits, long KeyMisses, long TerminalTransitions, long UnsupportedTransitions,
    int RolloutCalls, long KeyCharacters, int MaxTreeDepth,
    TimeSpan SampleTime, TimeSpan TreeActionTime, TimeSpan KeyTime, TimeSpan LookupTime,
    TimeSpan ExpansionTime, TimeSpan RolloutTime,
    bool CardProjectionEnabled, InformationDepthStatistics[] Depths, InformationEdgeStatistics[] RootEdges)
{
    // Character count is reference-string only; integer count is compact only.
    // Neither counter measures allocated bytes.
    public InformationKeyMode KeyMode { get; init; }
    public WorldSamplingMode SamplingMode { get; init; }
    public long KeyIntegers { get; init; }
}

public readonly record struct InformationDepthStatistics(int Depth, int Nodes, int ZeroVisitNodes,
    int OneVisitNodes, long NodeVisits, long Edges, long VisitedEdges, long EdgeVisits,
    long Outcomes, long MultiOutcomeEdges, int MaxOutcomesPerEdge, int MaxNodeVisits,
    long ProjectionEligible, long IdentityGroups, long UnorderedHandGroups);

public readonly record struct InformationEdgeStatistics(CombatAction Action, int Visits, double? MeanFitness,
    int Outcomes, int MaxOutcomeVisits, int ProjectionEligible, int IdentityGroups, int UnorderedHandGroups);
