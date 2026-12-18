using SpireSim2.Core;

namespace SpireSim2.Search;

// Actual reached state nodes, not the reference tree's allocated child slots.
// StoredKeyIntegers counts payload only; it is not managed/peak memory.
public sealed record MctsGraphStatistics(
    int StateNodes, int ExpandedNodes, int AllocatedEdges, int LinkedEdges,
    int KeyLookups, int KeyHits, int TableEntries, int UnindexedNodes,
    int SharedNodes, int MaxIncomingEdges, long StoredKeyIntegers,
    long TreeActions, long RolloutActions, int RolloutCalls,
    long NodeVisits, long EdgeVisits);

public sealed record MctsTranspositionReport(MctsResult Result, MctsGraphStatistics Graph);

// Local fixed-world graph. Layer by depth (equivalent to remaining trajectory
// actions for one request), so every edge advances exactly one layer. Never
// share exact keys with information-set decisions or across requests.
internal sealed class MctsTranspositionGraph
{
    internal readonly record struct LayerKey(ExactStateKey Key, int Depth);
    internal struct Node
    {
        internal int Depth, FirstEdge, EdgeCount, Visits, Incoming;
    }
    internal struct Edge
    {
        internal CombatAction Action;
        internal int Target, Visits;
        internal double Sum;
    }

    private readonly List<Node> nodes = new() { new() };
    private readonly List<Edge> edges = new();
    private readonly Dictionary<LayerKey, int> table = new();
    private readonly ExactStateKeyBuffer scratch = new();
    private readonly int cap;
    private int expanded, linked, lookups, hits, unindexed, shared, maxIncoming;
    private long integers, nodeVisits, edgeVisits;

    internal MctsTranspositionGraph(int maxEntries)
    {
        if (maxEntries < 0) throw new ArgumentOutOfRangeException(nameof(maxEntries));
        cap = maxEntries;
    }

    internal Node GetNode(int id) => nodes[id];
    internal Edge GetEdge(int id) => edges[id];
    internal int NodeCount => nodes.Count;

    internal void Expand(int id, ReadOnlySpan<CombatAction> actions)
    {
        var node = nodes[id];
        if (node.EdgeCount != 0 || actions.Length == 0) throw new InvalidOperationException("Invalid graph expansion");
        node.FirstEdge = edges.Count;
        node.EdgeCount = actions.Length;
        nodes[id] = node;
        foreach (var a in actions) edges.Add(new Edge { Action = a, Target = -1 });
        expanded++;
    }

    // Only on a first traversal of a deterministic action edge do we key
    // the successor. Subsequent traversals reuse its resolved index.
    internal int Follow(int parentId, int edgeId, CombatState successor)
    {
        var parent = nodes[parentId];
        if (edgeId < parent.FirstEdge || edgeId - parent.FirstEdge >= parent.EdgeCount)
            throw new InvalidOperationException("Edge not owned by parent");
        var edge = edges[edgeId];
        if (edge.Target >= 0) return edge.Target;

        int depth = checked(parent.Depth + 1), target = -1;
        if (cap != 0)
        {
            lookups++;
            var key = scratch.CreateProbe(successor);
            if (table.TryGetValue(new(key, depth), out int existing))
            {
                target = existing;
                hits++;
            }
            else if (table.Count < cap)
            {
                target = nodes.Count;
                nodes.Add(new Node { Depth = depth });
                table.Add(new(key.Freeze(), depth), target);
                integers += key.Length;
            }
        }
        // Full/disabled tables degrade to independent nodes on new misses,
        // never evict a live index and still honor existing hits.
        if (target < 0)
        {
            target = nodes.Count;
            nodes.Add(new Node { Depth = depth });
            unindexed++;
        }

        edge.Target = target;
        edges[edgeId] = edge;
        var child = nodes[target];
        if (child.Depth != depth) throw new InvalidOperationException("Cross-layer graph link");
        child.Incoming++;
        if (child.Incoming == 2) shared++;
        maxIncoming = Math.Max(maxIncoming, child.Incoming);
        nodes[target] = child;
        linked++;
        return target;
    }

    // Only the actually traversed edges get visits/rewards. A shared node
    // aggregates arrivals from any parent; other incoming edges do NOT.
    // Increasing depth guarantees each node occurs at most once in this path.
    internal void Backup(List<int> path, double fitness)
    {
        int nodeId = 0;
        var root = nodes[0];
        root.Visits++; nodes[0] = root;
        nodeVisits++;
        foreach (int edgeId in path)
        {
            var parent = nodes[nodeId];
            if (edgeId < parent.FirstEdge || edgeId - parent.FirstEdge >= parent.EdgeCount)
                throw new InvalidOperationException("Invalid backup path");
            var edge = edges[edgeId];
            if (edge.Target < 0) throw new InvalidOperationException("Unlinked backup edge");
            edge.Visits++; edge.Sum += fitness;
            edges[edgeId] = edge;
            nodeId = edge.Target;
            var child = nodes[nodeId];
            child.Visits++; nodes[nodeId] = child;
            edgeVisits++; nodeVisits++;
        }
    }

    internal MctsGraphStatistics Report(long treeActions, long rolloutActions, int rolloutCalls)
    {
        if (linked != nodes.Count - 1 + hits || nodes.Count - 1 != table.Count + unindexed ||
            lookups != (cap == 0 ? 0 : linked) || linked > treeActions ||
            nodeVisits != edgeVisits + (long)nodes[0].Visits || edgeVisits > treeActions)
            throw new InvalidOperationException("Graph accounting mismatch");
        return new(nodes.Count, expanded, edges.Count, linked, lookups, hits, table.Count,
            unindexed, shared, maxIncoming, integers, treeActions, rolloutActions, rolloutCalls,
            nodeVisits, edgeVisits);
    }
}
