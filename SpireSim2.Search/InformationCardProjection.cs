using System.Text;
using SpireSim2.Core;

namespace SpireSim2.Search;

/// <summary>Diagnostic comparison only; never used as a search key or action mapping.
/// Preserves all exact-key fields except permutations of equal card instances,
/// and (optionally) hand order. Refuses suspended or card-referencing contexts.
/// Equality is not a proof of equivalent future transitions.</summary>
public static class InformationCardProjection
{
    public static bool TryCreate(CombatState s, out string identityOnly, out string unorderedHand)
    {
        identityOnly = unorderedHand = string.Empty;
        if (!InformationKey.Supports(s) || s.PendingDecision.Type != DecisionType.None) return false;
        int n = s.EntityCount;
        var canonicalToReal = Enumerable.Range(0, n).ToArray();
        var realToCanonical = Enumerable.Range(0, n).ToArray();
        var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var positions = new int[n];
        foreach (var pile in Enum.GetValues<PileType>())
        {
            var cards = s.Pile(pile);
            for (int i = 0; i < cards.Length; i++) positions[cards[i]] = i;
        }
        for (int id = 0; id < n; id++)
        {
            if (!s.IsAlive(id)) continue;
            var e = s.GetEntity(id);
            if (e.OwnerId != CombatState.InvalidEntityId &&
                s.IsAlive(e.OwnerId) && s.GetEntity(e.OwnerId).Type == EntityType.Card) return false;
            if (e.Type != EntityType.Card) continue;
            if (e.OwnerId != CombatState.InvalidEntityId) return false;
            // Group by definition, upgrade and complete sparse attribute presence/value signature.
            var b = new StringBuilder().Append(e.DefinitionId).Append(',').Append(s.Card(id).Upgraded ? 1 : 0);
            ref var attrs = ref s.Attributes(id);
            foreach (var type in Enum.GetValues<AttributeType>())
            {
                b.Append(',').Append(attrs.Exists(type) ? 1 : 0);
                if (attrs.Exists(type)) b.Append(',').Append(attrs.GetOrDefault(type));
            }
            string signature = b.ToString();
            if (!groups.TryGetValue(signature, out var group)) groups.Add(signature, group = new());
            group.Add(id); // canonical slots are always in increasing ID order
        }
        for (int i = 0; i < (int)EventType.Count; i++)
            foreach (int id in s.Subscribers((EventType)i))
                if (s.IsAlive(id) && s.GetEntity(id).Type == EntityType.Card) return false;

        foreach (var group in groups.Values)
        {
            var ordered = group.OrderBy(id => s.Card(id).Pile)
                .ThenBy(id => s.Card(id).Pile is PileType.Draw or PileType.None ? id : positions[id]).ToArray();
            for (int i = 0; i < group.Count; i++)
            {
                canonicalToReal[group[i]] = ordered[i];
                realToCanonical[ordered[i]] = group[i];
            }
        }
        identityOnly = InformationKey.CreateCore(s, canonicalToReal, realToCanonical, false);
        unorderedHand = InformationKey.CreateCore(s, canonicalToReal, realToCanonical, true);
        return true;
    }
}
