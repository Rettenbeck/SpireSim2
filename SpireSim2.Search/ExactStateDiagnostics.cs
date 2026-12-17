using System.Diagnostics;
using SpireSim2.Core;

namespace SpireSim2.Search;

// ObservedNodes counts different reached action histories (DFS visits or first
// actual arrival at each MCTS node), not MCTS replays or rollout-only states.
// A same-depth repeat has the same remaining DFS depth budget; neither that
// nor a cross-depth repeat is a measured saved subtree or proof of merge safety.
public sealed record ExactStateDiagnostics(
    int ObservedNodes, int UniqueStates, int SameDepthDuplicates, int CrossDepthNewPairs,
    int OngoingSameDepthDuplicates, int TerminalDuplicates, long StoredKeyIntegers,
    bool Truncated, TimeSpan TrackingTime, ExactStateDepthStatistics[] Depths)
{
    public int DuplicateStates => ObservedNodes - UniqueStates;
    public int UniqueStateDepthPairs => ObservedNodes - SameDepthDuplicates;
}

public readonly record struct ExactStateDepthStatistics(
    int Depth, int Nodes, int UniqueFirstSeen, int SameDepthDuplicates, int CrossDepthNewPairs,
    int OngoingSameDepthDuplicates, int TerminalNodes, int TerminalDuplicates);

public sealed record DfsExactStateReport(SearchResult Result, ExactStateDiagnostics Diagnostics);
public sealed record MctsExactStateReport(MctsResult Result, ExactStateDiagnostics Diagnostics);

// Allocated only for opted-in diagnostics. Frozen keys contain no CombatState
// references, and search never consults this table for action choices/pruning.
internal sealed class ExactStateDiagnosticsCollector
{
    private sealed class Seen(int firstDepth)
    {
        private HashSet<int>? otherDepths;
        // True if already observed at this depth. Avoid a per-key set unless
        // the same state is reached at multiple depths.
        internal bool RepeatAt(int depth)
        {
            if (depth == firstDepth) return true;
            return !(otherDepths ??= new()).Add(depth);
        }
    }

    private readonly ExactStateKeyBuffer buffer = new();
    private readonly Dictionary<ExactStateKey, Seen> seen = new();
    private readonly Dictionary<int, ExactStateDepthStatistics> byDepth = new();
    private HashSet<int>? reachedTreeNodes;
    private readonly int cap;
    private int observed, sameDepth, crossDepth, ongoingSameDepth, terminalRepeats;
    private long storedIntegers, ticks;
    private bool truncated;

    internal ExactStateDiagnosticsCollector(int maxTrackedNodes)
    {
        if (maxTrackedNodes <= 0) throw new ArgumentOutOfRangeException(nameof(maxTrackedNodes));
        cap = maxTrackedNodes;
    }

    internal void ObserveTreeNode(int index, CombatState state, int depth)
    {
        // MCTS replays the same action history repeatedly. Only first arrival
        // counts; allocated but never visited children and rollout states do not.
        if (truncated || !(reachedTreeNodes ??= new()).Add(index)) return;
        Observe(state, depth);
    }

    internal void Observe(CombatState state, int depth)
    {
        if (truncated) return;
        if (observed >= cap) { truncated = true; return; }
        long start = Stopwatch.GetTimestamp();
        var key = buffer.CreateProbe(state);
        bool duplicate = seen.TryGetValue(key, out var entry);
        bool repeatedDepth = duplicate && entry!.RepeatAt(depth);
        bool terminal = state.Outcome != CombatOutcome.Ongoing;
        byDepth.TryGetValue(depth, out var row);
        row = row with { Depth = depth, Nodes = row.Nodes + 1,
            TerminalNodes = row.TerminalNodes + (terminal ? 1 : 0) };
        if (!duplicate)
        {
            seen.Add(key.Freeze(), new(depth));
            storedIntegers += key.Length;
            row = row with { UniqueFirstSeen = row.UniqueFirstSeen + 1 };
        }
        else
        {
            if (repeatedDepth)
            {
                sameDepth++;
                row = row with { SameDepthDuplicates = row.SameDepthDuplicates + 1 };
                if (!terminal)
                {
                    ongoingSameDepth++;
                    row = row with { OngoingSameDepthDuplicates = row.OngoingSameDepthDuplicates + 1 };
                }
            }
            else
            {
                crossDepth++;
                row = row with { CrossDepthNewPairs = row.CrossDepthNewPairs + 1 };
            }
            if (terminal)
            {
                terminalRepeats++;
                row = row with { TerminalDuplicates = row.TerminalDuplicates + 1 };
            }
        }
        byDepth[depth] = row;
        observed++;
        ticks += Stopwatch.GetTimestamp() - start;
    }

    internal ExactStateDiagnostics Report() => new(observed, seen.Count, sameDepth, crossDepth,
        ongoingSameDepth, terminalRepeats, storedIntegers, truncated,
        TimeSpan.FromSeconds((double)ticks / Stopwatch.Frequency),
        byDepth.Values.OrderBy(x => x.Depth).ToArray());
}
