using SpireSim2.Core;

namespace SpireSim2.Search;

// Counts actual probe work and owned payload, not the hypothetical number of
// skipped descendants or managed memory (capacity/object overhead omitted).
public sealed record DfsTranspositionStatistics(
    long Lookups, long Hits, long Reservations, int CompletedEntries, long AbandonedEntries,
    long CapacityMisses, int PeakEntries, long StoredKeyIntegers, long PeakKeyIntegers)
{
    public long Misses => Lookups - Hits;
}

public sealed record DfsTranspositionReport(SearchResult Result, DfsTranspositionStatistics Table);

// Per DFS call, pure deterministic evaluator and immutable simulator definitions.
// Cache is a completed bounded-subtree marker, NOT a cached scalar fitness.
// Earlier full DFS traversal already submitted all terminal values to the
// global incumbent and recorded depth cutoffs. First equal optimum keeps its
// earlier witness. No suffix/state/reference retained, no cross-call reuse.
internal sealed class DfsTranspositionTable
{
    internal readonly record struct Ticket(ExactStateKey Key, int RemainingDepth);

    private readonly HashSet<Ticket> completed = new();
    private readonly ExactStateKeyBuffer scratch = new();
    private readonly int capacity;
    private int active, peakEntries;
    private long lookups, hits, reservations, abandoned, capacityMisses;
    private long storedIntegers, activeIntegers, peakIntegers;

    internal DfsTranspositionTable(int maxEntries)
    {
        if (maxEntries <= 0) throw new ArgumentOutOfRangeException(nameof(maxEntries));
        capacity = maxEntries;
    }

    // Only called for ongoing nodes with strictly positive remaining depth.
    // Reservations are held by the current recursion frames, NOT in the set.
    // A repeat on the current ancestry has a smaller remaining depth, hence
    // cannot hit an active reservation. Bounded recursion handles cycles.
    internal bool TrySkipOrReserve(CombatState state, int remainingDepth, out Ticket? ticket)
    {
        if (remainingDepth <= 0) throw new ArgumentOutOfRangeException(nameof(remainingDepth));
        ticket = null;
        lookups++;
        var key = scratch.CreateProbe(state);
        if (completed.Contains(new(key, remainingDepth)))
        {
            hits++;
            return true;
        }

        // Even when full, completed entries stay usable. No eviction or pruning
        // due to capacity. Include suspended reservations in the entry limit.
        if (active >= capacity - completed.Count)
        {
            capacityMisses++;
            return false;
        }
        ticket = new Ticket(key.Freeze(), remainingDepth);
        active++;
        reservations++;
        activeIntegers += key.Length;
        peakEntries = Math.Max(peakEntries, completed.Count + active);
        peakIntegers = Math.Max(peakIntegers, storedIntegers + activeIntegers);
        return false;
    }

    // complete means ALL children traversed or safely skipped under the same
    // remaining-depth bound (depth cutoffs allowed, global stops NOT allowed).
    internal void Finish(Ticket ticket, bool complete)
    {
        active--;
        activeIntegers -= ticket.Key.Length;
        if (complete)
        {
            if (!completed.Add(ticket))
                throw new InvalidOperationException("Duplicate completed reservation");
            storedIntegers += ticket.Key.Length;
        }
        else abandoned++;
    }

    internal DfsTranspositionStatistics Report()
    {
        if (active != 0 || activeIntegers != 0 ||
            reservations != completed.Count + abandoned ||
            lookups != hits + reservations + capacityMisses)
            throw new InvalidOperationException("Transposition table accounting mismatch");
        return new(lookups, hits, reservations, completed.Count, abandoned, capacityMisses,
            peakEntries, storedIntegers, peakIntegers);
    }
}
