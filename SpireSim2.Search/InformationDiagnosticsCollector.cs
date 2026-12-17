using System.Diagnostics;
using SpireSim2.Core;

namespace SpireSim2.Search;

public sealed partial class InformationSetMonteCarloTreeSearch
{
    private sealed class DiagnosticsCollector<TKey>(bool inspectCardIdentity, InformationKeyMode mode, WorldSamplingMode samplingMode) where TKey : notnull
    {
        private sealed class Groups
        {
            public int Eligible;
            public readonly HashSet<string> Identity = new(StringComparer.Ordinal);
            public readonly HashSet<string> UnorderedHand = new(StringComparer.Ordinal);
        }
        // No additional storage on the ordinary search tree itself.
        private readonly Dictionary<Edge<TKey>, Groups>? projections = inspectCardIdentity ? new() : null;
        public int Samples, RolloutCalls, MaxTreeDepth;
        public long TreeActions, RolloutActions, KeyCalls, KeyHits, KeyMisses,
            TerminalTransitions, UnsupportedTransitions, KeyElements;
        public long SampleTicks, TreeActionTicks, KeyTicks, LookupTicks, ExpansionTicks, RolloutTicks;
        public InformationSearchDiagnostics? Report;

        public void ObserveNewOutcome(Edge<TKey> edge, CombatState s)
        {
            if (projections == null || !InformationCardProjection.TryCreate(s, out string identity, out string unordered)) return;
            if (!projections.TryGetValue(edge, out var groups)) projections.Add(edge, groups = new());
            groups.Eligible++;
            groups.Identity.Add(identity);
            groups.UnorderedHand.Add(unordered);
        }

        public void Finish(Node<TKey> root, MctsResult result)
        {
            // Post-search linear traversal; not part of Result.Elapsed.
            var depths = new InformationDepthStatistics[MaxTreeDepth + 1];
            for (int i = 0; i < depths.Length; i++) depths[i] = depths[i] with { Depth = i };
            var stack = new Stack<(Node<TKey> Node, int Depth)>();
            stack.Push((root, 0));
            while (stack.Count > 0)
            {
                var (node, depth) = stack.Pop();
                var d = depths[depth];
                d = d with
                {
                    Nodes = d.Nodes + 1,
                    ZeroVisitNodes = d.ZeroVisitNodes + (node.Visits == 0 ? 1 : 0),
                    OneVisitNodes = d.OneVisitNodes + (node.Visits == 1 ? 1 : 0),
                    NodeVisits = d.NodeVisits + node.Visits,
                    MaxNodeVisits = Math.Max(d.MaxNodeVisits, node.Visits),
                    Edges = d.Edges + node.Edges.Length
                };
                foreach (var edge in node.Edges)
                {
                    var g = GetGroups(edge);
                    int n = edge.Outcomes.Count;
                    d = d with
                    {
                        VisitedEdges = d.VisitedEdges + (edge.Visits > 0 ? 1 : 0),
                        EdgeVisits = d.EdgeVisits + edge.Visits,
                        Outcomes = d.Outcomes + n,
                        MultiOutcomeEdges = d.MultiOutcomeEdges + (n > 1 ? 1 : 0),
                        MaxOutcomesPerEdge = Math.Max(d.MaxOutcomesPerEdge, n),
                        ProjectionEligible = d.ProjectionEligible + (g?.Eligible ?? 0),
                        IdentityGroups = d.IdentityGroups + (g?.Identity.Count ?? 0),
                        UnorderedHandGroups = d.UnorderedHandGroups + (g?.UnorderedHand.Count ?? 0)
                    };
                    foreach (var child in edge.Outcomes.Values) stack.Push((child, depth + 1));
                }
                depths[depth] = d;
            }
            var edges = root.Edges.Select(e =>
            {
                var g = GetGroups(e);
                int maxVisits = e.Outcomes.Count == 0 ? 0 : e.Outcomes.Values.Max(n => n.Visits);
                return new InformationEdgeStatistics(e.Action, e.Visits, e.Visits == 0 ? null : e.Sum / e.Visits,
                    e.Outcomes.Count, maxVisits, g?.Eligible ?? 0, g?.Identity.Count ?? 0, g?.UnorderedHand.Count ?? 0);
            }).ToArray();
            static TimeSpan Duration(long ticks) => TimeSpan.FromSeconds((double)ticks / Stopwatch.Frequency);
            Report = new(result, Samples, TreeActions, RolloutActions, KeyCalls, KeyHits, KeyMisses,
                TerminalTransitions, UnsupportedTransitions, RolloutCalls, mode == InformationKeyMode.ReferenceString ? KeyElements : 0, MaxTreeDepth,
                Duration(SampleTicks), Duration(TreeActionTicks), Duration(KeyTicks), Duration(LookupTicks),
                Duration(ExpansionTicks), Duration(RolloutTicks), inspectCardIdentity, depths, edges)
            { KeyMode = mode, SamplingMode = samplingMode, KeyIntegers = mode == InformationKeyMode.Compact ? KeyElements : 0 };
        }
        private Groups? GetGroups(Edge<TKey> edge) =>
            projections != null && projections.TryGetValue(edge, out var groups) ? groups : null;
    }
}
