using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

[MemoryDiagnoser]
public class RolloutBenchmarks
{
    private const int BatchSize = 256;
    [Params(1, 3)] public int Enemies { get; set; }
    private CombatState root = null!;
    private RandomRollout rollout = null!;
    private readonly HpEvaluator evaluator = new();
    [GlobalSetup] public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create()); root = new(42);
        root.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < Enemies; i++) root.CreateCreature(EntityType.Enemy, 0, 40);
        CardId[] deck = [CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike, CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash, CardId.ShrugItOff, CardId.BurningPact, CardId.SwordBoomerang, CardId.FeelNoPain];
        foreach (var id in deck) root.CreateCard((int)id, PileType.Draw);
        root.ShuffleDrawPile(); sim.StartCombat(root); rollout = new(sim);
        var first = RunBatch(); var second = RunBatch();
        if (first != second) throw new InvalidOperationException("Non-deterministic rollout batch");
        Console.WriteLine($"Rollout: enemies={Enemies}, samples={BatchSize}, actions={first.Actions}, turns={first.Turns}, wins={first.Wins}, losses={first.Losses}, incomplete={first.Incomplete}, fitnessSum={first.FitnessSum:R}, hpSum={first.HpSum}");
    }
    public readonly record struct BatchResult(long Actions, long Turns, int Wins, int Losses, int Incomplete, double FitnessSum, long HpSum);
    // BDN reports time and allocation per rollout, not per 256-rollout batch.
    [Benchmark(OperationsPerInvoke = BatchSize)] public BatchResult RunBatch()
    {
        var rng = new Pcg32(123, 17);
        long actions = 0, turns = 0, hp = 0; int wins = 0, losses = 0, incomplete = 0; double fitness = 0;
        for (int i = 0; i < BatchSize; i++)
        {
            var r = rollout.Run(root, evaluator, 80, ref rng);
            actions += r.Actions; turns += r.Turns; hp += r.RemainingHp;
            if (r.Status == RolloutStatus.Victory) wins++;
            else if (r.Status == RolloutStatus.Defeat) losses++;
            else incomplete++;
            fitness += r.Fitness ?? 0; // sum over completed samples only; denominator is wins+losses
        }
        return new(actions, turns, wins, losses, incomplete, fitness, hp);
    }
}
