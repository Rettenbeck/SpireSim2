using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;

// All action cases include a warmed CopyFrom reset. No production instrumentation.
[MemoryDiagnoser]
public class DamagePathBenchmarks
{
    [Params(1, 3)] public int Enemies { get; set; }
    [Params(false, true)] public bool Override { get; set; }
    private CombatSimulator sim = null!;
    private CombatState source = null!, target = null!;
    private CombatAction strike, area;
    [GlobalSetup] public void Setup()
    {
        sim = new(StarterData.Create()); source = new(42);
        source.CreateCreature(EntityType.Player, 0, 80);
        int enemy = -1;
        for (int i = 0; i < Enemies; i++) enemy = source.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(source); source.Player.Stars = 3;
        int a = source.CreateCard((int)CardId.Strike, PileType.Hand);
        int b = source.CreateCard((int)CardId.AstralPulse, PileType.Hand);
        if (Override) { source.Attributes(a).GetOrAdd(AttributeType.AttackDamage) = 6; source.Attributes(b).GetOrAdd(AttributeType.AttackDamage) = 6; }
        strike = new(ActionType.PlayCard, a, enemy); area = new(ActionType.PlayCard, b);
        target = source.Clone(); Reset(); Strike(); Area();
    }
    [Benchmark] public CombatState Reset() { target.CopyFrom(source); return target; }
    [Benchmark] public CombatState Strike() { target.CopyFrom(source); sim.ApplyAction(target, strike); return target; }
    [Benchmark] public CombatState Area() { target.CopyFrom(source); sim.ApplyAction(target, area); return target; }
}

[MemoryDiagnoser]
public class ListenerScalingBenchmarks
{
    [Params(0, 1, 8, 32)] public int Listeners { get; set; }
    private CombatSimulator sim = null!;
    private CombatState source = null!, target = null!;
    private CombatAction action;
    private int player, enemy;
    [GlobalSetup] public void Setup()
    {
        sim = new(StarterData.Create()); source = new(42);
        player = source.CreateCreature(EntityType.Player, 0, 80);
        enemy = source.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(source);
        // Synthetic independent listeners: player-owned Thorns do not match this hit.
        for (int i = 0; i < Listeners; i++) sim.CreateOwned(source, EntityType.Buff, (int)BuffId.Thorns, player, 1);
        int card = source.CreateCard((int)CardId.Strike, PileType.Hand);
        action = new(ActionType.PlayCard, card, enemy); target = source.Clone();
        Reset(); Attack(); RegisterAndRemove();
    }
    [Benchmark] public CombatState Reset() { target.CopyFrom(source); return target; }
    [Benchmark] public CombatState Attack() { target.CopyFrom(source); sim.ApplyAction(target, action); return target; }
    [Benchmark] public CombatState RegisterAndRemove()
    {
        target.CopyFrom(source);
        int id = sim.CreateOwned(target, EntityType.Buff, (int)BuffId.Thorns, enemy, 1);
        target.DeleteEntity(id); return target;
    }
}

[MemoryDiagnoser]
public class TombstoneBenchmarks
{
    [Params(60, 200, 500, 2000)] public int HistoricalEntities { get; set; }
    private CombatSimulator sim = null!;
    private CombatState source = null!, target = null!;
    private CombatAction action;
    private int card;
    private readonly CombatAction[] actions = new CombatAction[64];
    [GlobalSetup] public void Setup()
    {
        sim = new(StarterData.Create()); source = new(42);
        source.CreateCreature(EntityType.Player, 0, 80);
        int enemy = -1;
        for (int i = 0; i < 3; i++) enemy = source.CreateCreature(EntityType.Enemy, 0, 100);
        for (int i = 0; i < HistoricalEntities - 60; i++) { int id = source.CreateCard((int)CardId.Strike); source.DeleteEntity(id); }
        for (int i = 0; i < 56; i++) source.CreateCard((int)CardId.Strike, PileType.Draw);
        sim.StartCombat(source); card = source.Pile(PileType.Hand)[0];
        action = new(ActionType.PlayCard, card, enemy); target = source.Clone();
        Reset(); LegalActions(); Attack(); CopyCard();
    }
    [Benchmark] public CombatState Reset() { target.CopyFrom(source); return target; }
    [Benchmark] public int LegalActions() => sim.GetLegalActions(source, actions);
    [Benchmark] public CombatState Attack() { target.CopyFrom(source); sim.ApplyAction(target, action); return target; }
    [Benchmark] public int CopyCard() { target.CopyFrom(source); return sim.CopyCard(target, card, PileType.Discard); }
}

[MemoryDiagnoser]
public class CombatTrajectoryBenchmarks
{
    [Params(1, 3)] public int Enemies { get; set; }
    private CombatSimulator sim = null!;
    private CombatState source = null!, target = null!;
    private readonly CombatAction[] actions = new CombatAction[128];
    [GlobalSetup] public void Setup()
    {
        sim = new(StarterData.Create()); source = new(42);
        source.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < Enemies; i++) source.CreateCreature(EntityType.Enemy, 0, 40);
        CardId[] deck = [CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike, CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash, CardId.ShrugItOff, CardId.BurningPact, CardId.SwordBoomerang, CardId.FeelNoPain];
        foreach (var id in deck) source.CreateCard((int)id, PileType.Draw);
        source.ShuffleDrawPile(); sim.StartCombat(source); target = source.Clone();
        int count = RunCombat(); var outcome = target.Outcome; int turn = target.Turn;
        if (RunCombat() != count || target.Outcome != outcome || target.Turn != turn) throw new InvalidOperationException("Non-deterministic trajectory");
        Console.WriteLine($"Trajectory: enemies={Enemies}, actions={count}, turns={turn}, outcome={outcome}");
    }
    [Benchmark] public int RunCombat()
    {
        target.CopyFrom(source); int count = 0;
        while (target.Outcome == CombatOutcome.Ongoing)
        {
            if (++count > 512) throw new InvalidOperationException("Trajectory action budget exceeded");
            int n = sim.GetLegalActions(target, actions);
            if (n <= 0 || n > actions.Length) throw new InvalidOperationException("Unexpected legal action count");
            // Fixed baseline policy: first attack, otherwise first playable card/selection, otherwise end turn.
            var chosen = actions[0];
            for (int i = 0; i < n; i++)
            {
                var candidate = actions[i];
                if (candidate.Type == ActionType.PlayCard && sim.GetCardDefinition(target, candidate.CardId).Type == CardType.Attack) { chosen = candidate; break; }
                if (chosen.Type == ActionType.EndTurn && candidate.Type == ActionType.PlayCard) chosen = candidate;
            }
            sim.ApplyAction(target, chosen);
        }
        return count;
    }
}
