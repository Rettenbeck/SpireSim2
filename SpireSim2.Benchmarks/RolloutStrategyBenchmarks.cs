using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class RolloutStrategyBenchmarkScenario
{
    internal static CombatState Create(CombatSimulator sim, string scenario)
    {
        if (scenario is "DOpening" or "DPending") return InformationBenchmarkScenario.Create(sim, scenario == "DPending");
        if (scenario != "A") throw new ArgumentOutOfRangeException(nameof(scenario));
        var root = new CombatState(50);
        root.CreateCreature(EntityType.Player, 0, 80); root.CreateCreature(EntityType.Enemy, 0, 40);
        foreach (var id in new[] { CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike,
            CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash, CardId.ShrugItOff,
            CardId.BurningPact, CardId.SwordBoomerang, CardId.FeelNoPain })
            root.CreateCard((int)id, PileType.Draw);
        root.ShuffleDrawPile(); sim.StartCombat(root);
        return root;
    }
}

[MemoryDiagnoser]
public class RolloutStrategyBenchmarks
{
    private const int BatchSize = 256;
    [Params("A", "DOpening", "DPending")] public string Scenario { get; set; } = null!;
    private CombatState root = null!;
    private RandomRollout uniform = null!, weighted = null!, mixed = null!;
    private readonly HpEvaluator evaluator = new();

    [GlobalSetup]
    public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        root = RolloutStrategyBenchmarkScenario.Create(sim, Scenario);
        uniform = new(sim);
        weighted = new(sim, RolloutStrategy.Weighted);
        mixed = new(sim, RolloutStrategy.Mixed);
        foreach (var (name, rollout) in new[] { ("Uniform", uniform), ("Weighted", weighted), ("Mixed", mixed) })
        {
            var a = Run(rollout); var b = Run(rollout);
            if (a != b || a.Wins + a.Losses + a.Incomplete != BatchSize)
                throw new InvalidOperationException("Rollout strategy batch disagreement");
            Console.WriteLine($"Rollout strategy benchmark: {Scenario}, {name}, samples={BatchSize}, actions={a.Actions}, turns={a.Turns}, wins={a.Wins}, losses={a.Losses}, incomplete={a.Incomplete}, fitnessSum={a.FitnessSum:R}, hpSum={a.HpSum}");
        }
    }

    // One workspace per strategy, warmed independently. BDN reports cost per
    // complete rollout invocation including its own seed initialization, not
    // cost per action. Work can vary between strategies.
    private RolloutBenchmarks.BatchResult Run(RandomRollout rollout)
    {
        long actions = 0, turns = 0, hp = 0;
        int wins = 0, losses = 0, incomplete = 0;
        double fitness = 0;
        for (ulong i = 0; i < BatchSize; i++)
        {
            var rng = new Pcg32(i, 17);
            var r = rollout.Run(root, evaluator, 80, ref rng);
            actions += r.Actions; turns += r.Turns; hp += r.RemainingHp;
            if (r.Status == RolloutStatus.Victory) wins++;
            else if (r.Status == RolloutStatus.Defeat) losses++;
            else incomplete++;
            fitness += r.Fitness ?? 0;
        }
        return new(actions, turns, wins, losses, incomplete, fitness, hp);
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = BatchSize)]
    public RolloutBenchmarks.BatchResult Uniform() => Run(uniform);
    [Benchmark(OperationsPerInvoke = BatchSize)]
    public RolloutBenchmarks.BatchResult Weighted() => Run(weighted);
    [Benchmark(OperationsPerInvoke = BatchSize)]
    public RolloutBenchmarks.BatchResult Mixed() => Run(mixed);
}

[MemoryDiagnoser]
public class MctsRolloutStrategyBenchmarks
{
    [Params("DOpening", "DPending")] public string Scenario { get; set; } = null!;
    [Params(6000, 30000)] public int Iterations { get; set; }
    private MonteCarloTreeSearch search = null!;
    private MctsRequest request = null!;

    [GlobalSetup]
    public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = RolloutStrategyBenchmarkScenario.Create(sim, Scenario);
        search = new(sim);
        request = new(root, new(Iterations, MaxActions: 512L * Iterations), new HpEvaluator(), CaptureBest: true);
        foreach (var strategy in new[] { RolloutStrategy.Uniform, RolloutStrategy.Weighted, RolloutStrategy.Mixed })
        {
            var r = strategy == RolloutStrategy.Uniform ? Uniform() : search.SearchWithRolloutStrategy(request, strategy);
            if (r.CompletedIterations != r.RootActions.Sum(x => x.Visits) ||
                r.Wins + r.Losses != r.CompletedIterations || r.Actions > request.Limits.MaxActions)
                throw new InvalidOperationException("MCTS rollout strategy accounting mismatch");
            Console.WriteLine($"MCTS rollout strategy benchmark: {Scenario}, {strategy}, iterations={r.CompletedIterations}, actions={r.Actions}, wins={r.Wins}, losses={r.Losses}, incomplete={r.IncompleteIterations}, best={r.BestFitness:R}, stop={r.StopReason}");
        }
    }

    [Benchmark(Baseline = true)] public MctsResult Uniform() => search.Search(request);
    [Benchmark] public MctsResult Weighted() => search.SearchWithRolloutStrategy(request, RolloutStrategy.Weighted);
    [Benchmark] public MctsResult Mixed() => search.SearchWithRolloutStrategy(request, RolloutStrategy.Mixed);
}
