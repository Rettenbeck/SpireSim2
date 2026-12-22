using SpireSim2.Core;

namespace SpireSim2.Workbench;

/// <summary>Observed direct effects and execution counts, not a causal utility
/// score. Chosen includes manual or solver-chosen plays; AutoPlayed is engine autoplay.</summary>
public readonly record struct CombatCardCounters(long Drawn = 0, long Chosen = 0, long AutoPlayed = 0,
    long Executions = 0, long EnergySpent = 0, long Damage = 0, long EnemyBlock = 0,
    long EnemyHp = 0, long BlockGained = 0)
{
    public long Overkill => Damage - EnemyBlock - EnemyHp;
    public double? ExecutionsPerDraw => Drawn == 0 ? null : (double)Executions / Drawn;
    public static CombatCardCounters operator +(CombatCardCounters a, CombatCardCounters b) =>
        new(a.Drawn + b.Drawn, a.Chosen + b.Chosen, a.AutoPlayed + b.AutoPlayed,
            a.Executions + b.Executions, a.EnergySpent + b.EnergySpent, a.Damage + b.Damage,
            a.EnemyBlock + b.EnemyBlock, a.EnemyHp + b.EnemyHp, a.BlockGained + b.BlockGained);

    internal static CombatCardCounters From(in CombatMetric m) => m.Kind switch
    {
        CombatMetricKind.CardDrawn => new(Drawn: 1),
        CombatMetricKind.ChosenPlay => new(Chosen: 1, EnergySpent: m.Amount),
        CombatMetricKind.AutoPlay => new(AutoPlayed: 1),
        CombatMetricKind.ExecutionStarted => new(Executions: 1),
        CombatMetricKind.OutgoingDamage => new(Damage: m.Amount, EnemyBlock: m.Absorbed, EnemyHp: m.HpLoss),
        CombatMetricKind.BlockGained => new(BlockGained: m.Amount),
        _ => default
    };
}

public sealed record CombatCardStatisticsRow(int? EntityId, CardId Definition, bool Upgraded,
    CombatCardCounters Counts)
{
    public string Name => DisplayNames.Card(Definition) + (Upgraded ? "+" : "");
    public string Identity => EntityId is int id ? $"{Name} [#{id}]" : Name;
}

public sealed record CombatStatisticsView(bool FromCombatStart, int OriginTurn, long RecordedDecisions,
    CombatCardCounters Total, IReadOnlyList<CombatCardStatisticsRow> ByDefinition,
    IReadOnlyList<CombatCardStatisticsRow> ByInstance, CombatCardCounters Unattributed,
    long StartingEnergy, long OpeningEnergyAdjustment, long EnergyGranted, long EnergyExpired,
    long EnergyRemoved, int RemainingEnergy,
    long StartingBlock, long OpeningBlockAdjustment, long BlockAbsorbed, long BlockExpired, int RemainingBlock,
    long IncomingDamage, long IncomingHpLost, long OtherHpLost, long HpGained, long Reshuffles)
{
    public long EnergyAvailable => StartingEnergy + OpeningEnergyAdjustment + EnergyGranted;
    public long EnergyBalanceDifference => EnergyAvailable - Total.EnergySpent - EnergyExpired - EnergyRemoved - RemainingEnergy;
    public long BlockAvailable => StartingBlock + OpeningBlockAdjustment + Total.BlockGained;
    public long BlockBalanceDifference => BlockAvailable - BlockAbsorbed - BlockExpired - RemainingBlock;
    public double? EnergyUseFraction => EnergyAvailable <= 0 ? null : (double)Total.EnergySpent / EnergyAvailable;
    public double? BlockUseFraction => BlockAvailable <= 0 ? null : (double)BlockAbsorbed / BlockAvailable;
    public double? DamagePerEnergy => Total.EnergySpent == 0 ? null : (double)Total.EnemyHp / Total.EnergySpent;
    public double? BlockPerEnergy => Total.EnergySpent == 0 ? null : (double)Total.BlockGained / Total.EnergySpent;
}

/// <summary>One sparse aggregate per recorded decision; prefix accumulator folds
/// evicted entries. No worlds, event logs, delegates or mutable references in
/// CombatState. Never shared with a search worker.</summary>
internal sealed class CombatStatisticsAccumulator
{
    internal readonly Dictionary<CombatMetricCard, CombatCardCounters> Cards = new();
    internal CombatCardCounters Total;
    internal bool FromCombatStart;
    internal int OriginTurn;
    internal long RecordedDecisions, StartingEnergy, OpeningEnergyAdjustment, EnergyGranted, EnergyExpired, EnergyRemoved;
    internal long StartingBlock, OpeningBlockAdjustment, BlockAbsorbed, BlockExpired;
    internal long IncomingDamage, IncomingHpLost, OtherHpLost, HpGained, Reshuffles;

    internal static CombatStatisticsAccumulator AtCheckpoint(CombatState state) => new()
    {
        OriginTurn = state.Turn, StartingEnergy = state.Player.Energy,
        StartingBlock = state.Creature(state.PlayerId).Block
    };

    internal void MarkOpening(CombatState state)
    {
        FromCombatStart = true;
        OriginTurn = 0;
        // A precombat recipe starts with no energy/block. Scenario editor may
        // override the resolved opening values; separate adjustments from effects.
        OpeningEnergyAdjustment = state.Player.Energy - (EnergyGranted - Total.EnergySpent - EnergyExpired - EnergyRemoved);
        OpeningBlockAdjustment = state.Creature(state.PlayerId).Block - (Total.BlockGained - BlockAbsorbed - BlockExpired);
    }

    internal void Record(in CombatMetric m)
    {
        var delta = CombatCardCounters.From(m);
        Total += delta;
        if (m.Card is CombatMetricCard card && delta != default)
            Cards[card] = Cards.GetValueOrDefault(card) + delta;
        switch (m.Kind)
        {
            case CombatMetricKind.EnergyGranted: EnergyGranted += m.Amount; break;
            case CombatMetricKind.EnergyExpired: EnergyExpired += m.Amount; break;
            case CombatMetricKind.EnergyRemoved: EnergyRemoved += m.Amount; break;
            case CombatMetricKind.IncomingDamage:
                IncomingDamage += m.Amount; BlockAbsorbed += m.Absorbed; IncomingHpLost += m.HpLoss; break;
            case CombatMetricKind.BlockExpired: BlockExpired += m.Amount; break;
            case CombatMetricKind.OtherHpLost: OtherHpLost += m.Amount; break;
            case CombatMetricKind.HpGained: HpGained += m.Amount; break;
            case CombatMetricKind.Reshuffle: Reshuffles += m.Amount; break;
        }
    }

    // Merge ONLY event deltas; the origin metadata of the receiver remains intact.
    internal void Merge(CombatStatisticsAccumulator other)
    {
        Total += other.Total;
        foreach (var (card, counts) in other.Cards) Cards[card] = Cards.GetValueOrDefault(card) + counts;
        RecordedDecisions += other.RecordedDecisions;
        EnergyGranted += other.EnergyGranted;
        EnergyExpired += other.EnergyExpired;
        EnergyRemoved += other.EnergyRemoved;
        BlockAbsorbed += other.BlockAbsorbed;
        BlockExpired += other.BlockExpired;
        IncomingDamage += other.IncomingDamage;
        IncomingHpLost += other.IncomingHpLost;
        OtherHpLost += other.OtherHpLost;
        HpGained += other.HpGained;
        Reshuffles += other.Reshuffles;
    }

    internal CombatStatisticsAccumulator Copy()
    {
        var copy = new CombatStatisticsAccumulator
        {
            FromCombatStart = FromCombatStart, OriginTurn = OriginTurn,
            StartingEnergy = StartingEnergy, OpeningEnergyAdjustment = OpeningEnergyAdjustment,
            StartingBlock = StartingBlock, OpeningBlockAdjustment = OpeningBlockAdjustment
        };
        copy.Merge(this);
        return copy;
    }

    internal CombatStatisticsView View(CombatState state)
    {
        // Include existing cards that have had no observed draw/play/effect (e.g.
        // an undrawn deck card or generated card). Past observed variants survive.
        var all = new Dictionary<CombatMetricCard, CombatCardCounters>(Cards);
        for (int id = 0; id < state.EntityCount; ++id)
            if (state.IsAlive(id) && state.GetEntity(id).Type == EntityType.Card)
                all.TryAdd(new(id, (CardId)state.GetEntity(id).DefinitionId, state.Card(id).Upgraded), default);
        var instances = all.Select(p => new CombatCardStatisticsRow(p.Key.EntityId, p.Key.Definition, p.Key.Upgraded, p.Value))
            .OrderBy(r => r.Name, StringComparer.Ordinal).ThenBy(r => r.EntityId).ToArray();
        var definitions = instances.GroupBy(r => (r.Definition, r.Upgraded))
            .Select(g => new CombatCardStatisticsRow(null, g.Key.Definition, g.Key.Upgraded,
                g.Aggregate(default(CombatCardCounters), (sum, row) => sum + row.Counts)))
            .OrderBy(r => r.Name, StringComparer.Ordinal).ToArray();
        // Direct power/reaction contributions have no card identity. Include
        // them in totals without assigning them to the currently selected card.
        var attributed = instances.Aggregate(default(CombatCardCounters), (sum, r) => sum + r.Counts);
        var unattributed = new CombatCardCounters(Total.Drawn - attributed.Drawn,
            Total.Chosen - attributed.Chosen, Total.AutoPlayed - attributed.AutoPlayed,
            Total.Executions - attributed.Executions, Total.EnergySpent - attributed.EnergySpent,
            Total.Damage - attributed.Damage, Total.EnemyBlock - attributed.EnemyBlock,
            Total.EnemyHp - attributed.EnemyHp, Total.BlockGained - attributed.BlockGained);
        return new(FromCombatStart, OriginTurn, RecordedDecisions, Total,
            Array.AsReadOnly(definitions), Array.AsReadOnly(instances), unattributed,
            StartingEnergy, OpeningEnergyAdjustment, EnergyGranted, EnergyExpired, EnergyRemoved, state.Player.Energy,
            StartingBlock, OpeningBlockAdjustment, BlockAbsorbed, BlockExpired, state.Creature(state.PlayerId).Block,
            IncomingDamage, IncomingHpLost, OtherHpLost, HpGained, Reshuffles);
    }
}

internal sealed class CombatStatisticsRecorder : ICombatMetricSink
{
    private CombatStatisticsAccumulator? active;
    public void Record(in CombatMetric metric) => active?.Record(metric);

    internal T Capture<T>(Func<T> operation, out CombatStatisticsAccumulator delta)
    {
        if (active is not null) throw new InvalidOperationException("Nested statistics capture.");
        var temporary = new CombatStatisticsAccumulator();
        active = temporary;
        try
        {
            var result = operation();
            delta = temporary;
            return result;
        }
        finally { active = null; }
    }
}
