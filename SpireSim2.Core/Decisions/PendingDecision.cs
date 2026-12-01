namespace SpireSim2.Core;

public enum DecisionType : byte { None, SelectCard }

// Value-only continuation. Legal options are derived from the current piles.
public readonly record struct PendingDecision(DecisionType Type, int SourceEntityId,
    PileType SourcePile, PileType DestinationPile, int Remaining, bool Optional, bool Upgrade=false);

internal static class CardSelection
{
    internal static int Encode(PileType source, PileType destination, bool optional)
    {
        // Only visible, stable card zones in phase 3. No hidden draw-pile choices.
        if(source is not (PileType.Hand or PileType.Discard or PileType.Exhaust) ||
           destination is not (PileType.Hand or PileType.Discard or PileType.Exhaust or PileType.Draw) || source==destination)
            throw new ArgumentException("Unsupported selection route");
        return (int)source | ((int)destination << 8) | (optional ? 1 << 16 : 0);
    }
    internal static PendingDecision Decode(EffectInstance e) => new(DecisionType.SelectCard,e.SourceId,
        (PileType)(e.SecondaryValue & 255),(PileType)((e.SecondaryValue >> 8)&255),e.Value,(e.SecondaryValue & (1<<16))!=0);
    internal static bool CanMove(CombatState s, PendingDecision d) => d.Remaining>0 &&
        s.Pile(d.SourcePile).Length>0 && (d.Upgrade || d.DestinationPile!=PileType.Hand || s.Pile(PileType.Hand).Length<10);
}
