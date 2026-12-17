using SpireSim2.Core;
using System.Text;

namespace SpireSim2.Search;

// Exact structural comparison of the restricted visible snapshot, not a state hash.
// History is represented by the tree path. Unknown draw order and RNG are omitted.
public static class InformationKey
{
    public static bool Supports(CombatState s)
    {
        if (s.Outcome != CombatOutcome.Ongoing || !s.IsPlayerTurn || s.Turn <= 0) return false;
        if (s.PendingDecision.Type == DecisionType.None)
            return s.EffectCount == 0 && s.Pile(PileType.Play).Length == 0;
        if (s.PendingDecision.Type != DecisionType.SelectCard ||
            s.PendingDecision.SourcePile is not (PileType.Hand or PileType.Discard or PileType.Exhaust) ||
            s.Pile(PileType.Play).Length != 1) return false;
        foreach (var e in s.Effects)
            if (e.Type is not (EffectType.DrawCards or EffectType.FinishCardPlay or EffectType.MoveSelectedCards)) return false;
        return true;
    }

    public static string Create(CombatState s) => CreateCore(s, null, null, false);

    // Non-null maps are used exclusively for diagnostic projections.
    internal static string CreateCore(CombatState s, int[]? canonicalToReal, int[]? realToCanonical, bool sortHand)
    {
        if (!Supports(s)) throw new ArgumentException("Unsupported information context", nameof(s));
        var b = new StringBuilder();
        void Add(int v) => b.Append(v).Append(',');
        void Sequence(ReadOnlySpan<int> values) { Add(values.Length); foreach (int v in values) Add(v); }
        Add(s.Turn); Add(s.PlayerId); Add(s.EntityCount);
        var p = s.Player;
        Add(p.Energy); Add(p.Stars); Add(p.Dexterity); Add(p.AttacksPlayedThisTurn);
        Add(p.CardsExhaustedThisTurn); Add(p.CardsExhaustedThisCombat); Add(p.HpLossEventsThisTurn); Add(p.HpLossEventsThisCombat);
        for (int slot = 0; slot < s.EntityCount; slot++)
        {
            int id = canonicalToReal == null ? slot : canonicalToReal[slot];
            if (!s.IsAlive(id)) { Add(0); continue; }
            var e = s.GetEntity(id); Add((int)e.Type); Add(e.DefinitionId); Add(e.OwnerId);
            switch (e.Type)
            {
                case EntityType.Player: case EntityType.Enemy: case EntityType.Pet:
                    var c = s.Creature(id); Add(c.MaxHp); Add(c.Hp); Add(c.Strength); Add(c.Block); Add(c.Vulnerable); Add(c.Weak); break;
                case EntityType.Card:
                    var card = s.Card(id); Add((int)card.Pile); Add(card.Upgraded ? 1 : 0); break;
                default: Add(s.Owned(id).Amount); break;
            }
            ref var a = ref s.Attributes(id);
            foreach (var type in Enum.GetValues<AttributeType>())
            { bool exists = a.Exists(type); Add(exists ? 1 : 0); if (exists) Add(a.GetOrDefault(type)); }
        }
        foreach (var pile in Enum.GetValues<PileType>())
            if (pile != PileType.Draw)
            {
                var values = s.Pile(pile);
                if (realToCanonical == null) Sequence(values);
                else
                {
                    var mapped = new int[values.Length];
                    for (int i = 0; i < values.Length; i++) mapped[i] = realToCanonical[values[i]];
                    if (sortHand && pile == PileType.Hand) Array.Sort(mapped);
                    Sequence(mapped);
                }
            }
        // Draw membership is already encoded by card IDs and pile tags above.
        for (int i = 0; i < (int)EventType.Count; i++) Sequence(s.Subscribers((EventType)i));
        var d = s.PendingDecision;
        Add((int)d.Type); Add(d.SourceEntityId); Add((int)d.SourcePile); Add((int)d.DestinationPile);
        Add(d.Remaining); Add(d.Optional ? 1 : 0); Add(d.Upgrade ? 1 : 0);
        Add(s.EffectCount);
        foreach (var e in s.Effects)
        {
            Add((int)e.Type); Add(e.SourceId); Add(e.TargetId); Add(e.Value); Add(e.SecondaryValue);
            Add((int)e.Event.Type); Add(e.Event.SourceId); Add(e.Event.TargetId); Add(e.Event.CardId); Add(e.Event.Value); Add(e.Event.IsAttack ? 1 : 0);
        }
        return b.ToString();
    }
}
