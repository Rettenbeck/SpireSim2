using SpireSim2.Core;

namespace SpireSim2.Search;

/// <summary>Restricted observation at a supported player decision. All card identities and
/// attributes are assumed known, but unknown draw positions and future RNG are not.
/// The caller supplies only genuinely observed positions (zero = bottom).
/// Not a general observation-history or belief model.</summary>
public sealed class CombatObservation
{
    private readonly CombatState template;
    private readonly int[] unknownPositions;
    private readonly int[] unknownCards;
    private readonly int[] canonicalDraw;
    private readonly CombatAction[] actions;
    public ReadOnlySpan<CombatAction> LegalActions => actions;
    public ReadOnlySpan<int> UnknownDrawCards => unknownCards;
    public int DrawCount => canonicalDraw.Length;

    public CombatObservation(CombatSimulator simulator, CombatState source,
        IReadOnlyDictionary<int, int>? knownDrawPositions = null)
    {
        ArgumentNullException.ThrowIfNull(simulator);
        ArgumentNullException.ThrowIfNull(source);
        bool pending = source.PendingDecision.Type == DecisionType.SelectCard;
        if (source.Outcome != CombatOutcome.Ongoing || source.Turn <= 0 || !source.IsPlayerTurn ||
            (!pending && (source.EffectCount != 0 || source.PendingDecision.Type != DecisionType.None ||
                source.Pile(PileType.Play).Length != 0)))
            throw new ArgumentException("Only settled player decisions are supported.", nameof(source));
        if (pending)
        {
            // Restricted continuation audit: simple visible selections, no reserved hidden cards.
            if (source.PendingDecision.SourcePile is not (PileType.Hand or PileType.Discard or PileType.Exhaust) ||
                source.Pile(PileType.Play).Length != 1)
                throw new ArgumentException("Unsupported selection context.", nameof(source));
            foreach (var effect in source.Effects)
                if (effect.Type is not (EffectType.DrawCards or EffectType.FinishCardPlay or EffectType.MoveSelectedCards))
                    throw new ArgumentException("Unsupported suspended continuation.", nameof(source));
        }
        canonicalDraw = source.Pile(PileType.Draw).ToArray();
        var known = new bool[canonicalDraw.Length];
        if (knownDrawPositions != null)
            foreach (var pair in knownDrawPositions)
            {
                if ((uint)pair.Key >= (uint)canonicalDraw.Length || canonicalDraw[pair.Key] != pair.Value)
                    throw new ArgumentException("Known draw position contradicts source.", nameof(knownDrawPositions));
                known[pair.Key] = true;
            }
        unknownPositions = Enumerable.Range(0, known.Length).Where(i => !known[i]).ToArray();
        unknownCards = unknownPositions.Select(i => canonicalDraw[i]).OrderBy(id => id).ToArray();
        for (int i = 0; i < unknownPositions.Length; i++) canonicalDraw[unknownPositions[i]] = unknownCards[i];
        template = source.Clone();
        SetDraw(template, canonicalDraw);
        // Never retain the real future RNG state in the observation.
        template.DeckRng = new Pcg32(0, 1);
        template.EnemyRng = new Pcg32(0, 2);
        template.EffectRng = new Pcg32(0, 3);
        actions = new CombatAction[simulator.GetLegalActions(template, Span<CombatAction>.Empty)];
        simulator.GetLegalActions(template, actions);
    }

    public bool TryGetKnownDrawCard(int position, out int cardId)
    {
        if ((uint)position >= (uint)canonicalDraw.Length) throw new ArgumentOutOfRangeException(nameof(position));
        if (Array.BinarySearch(unknownPositions, position) >= 0) { cardId = CombatState.InvalidEntityId; return false; }
        cardId = canonicalDraw[position]; return true;
    }

    /// <summary>Sample a fresh independent world; seed must be independent of hidden game RNG.</summary>
    public CombatState Sample(ulong seed)
    {
        var result = template.Clone();
        var order = (int[])canonicalDraw.Clone();
        FinishSample(result, order, seed);
        return result;
    }

    /// <summary>Internal borrowed-world path. Destination and scratch must be exclusively
    /// owned by the caller. No reference to either is retained by the observation.</summary>
    internal void SampleInto(ulong seed, CombatState destination, Span<int> scratch)
    {
        if (scratch.Length < canonicalDraw.Length)
            throw new ArgumentException("Insufficient sampling scratch.", nameof(scratch));
        destination.CopyFrom(template);
        var order = scratch[..canonicalDraw.Length];
        canonicalDraw.AsSpan().CopyTo(order);
        FinishSample(destination, order, seed);
    }

    // Share precisely the same permutation and RNG initialization for the
    // fresh-clone reference and the reusable workspace.
    private void FinishSample(CombatState result, Span<int> order, ulong seed)
    {
        var rng = new Pcg32(seed, 19);
        for (int i = unknownPositions.Length - 1; i > 0; i--)
        {
            int a = unknownPositions[i], b = unknownPositions[rng.NextInt(i + 1)];
            (order[a], order[b]) = (order[b], order[a]);
        }
        SetDraw(result, order);
        result.DeckRng = new Pcg32(seed, 1);
        result.EnemyRng = new Pcg32(seed, 2);
        result.EffectRng = new Pcg32(seed, 3);
    }

    private static void SetDraw(CombatState state, ReadOnlySpan<int> order)
    {
        // Raw moves between None and Draw do not trigger reactions or exhaust counters.
        foreach (int id in order) state.MoveCard(id, PileType.None);
        foreach (int id in order) state.MoveCard(id, PileType.Draw);
    }
}
