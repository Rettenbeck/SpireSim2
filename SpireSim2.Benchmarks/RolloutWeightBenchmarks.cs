using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

[MemoryDiagnoser]
public class RolloutWeightBenchmarks
{
    private const int BatchSize = 256;
    [Params("A", "DOpening", "DPending")] public string Scenario { get; set; } = null!;
    [Params(1, 2, 4, 8, 16)] public int Weight { get; set; }
    private CombatState root = null!;
    private RandomRollout rollout = null!;
    private readonly HpEvaluator evaluator = new();

    [GlobalSetup]
    public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        root = RolloutStrategyBenchmarkScenario.Create(sim, Scenario);
        rollout = new(sim, Weight);
        var a = Run(); var b = Run();
        if (a != b || a.Wins + a.Losses + a.Incomplete != BatchSize)
            throw new InvalidOperationException("Rollout weight batch disagreement");
        Console.WriteLine($"Rollout weight benchmark: {Scenario}, weight={Weight}, samples={BatchSize}, actions={a.Actions}, turns={a.Turns}, wins={a.Wins}, losses={a.Losses}, incomplete={a.Incomplete}, fitnessSum={a.FitnessSum:R}, hpSum={a.HpSum}");
    }

    // Same independently seeded/workspace-warmed batch as 6.3b.1.
    [Benchmark(OperationsPerInvoke = BatchSize)]
    public RolloutBenchmarks.BatchResult Run()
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
}

[MemoryDiagnoser]
public class MctsRolloutWeightBenchmarks
{
    [Params("DOpening", "DPending")] public string Scenario { get; set; } = null!;
    [Params(1, 2, 4, 8, 16)] public int Weight { get; set; }
    [Params(6000)] public int Iterations { get; set; }
    private MonteCarloTreeSearch search = null!;
    private MctsRequest request = null!;

    [GlobalSetup]
    public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = RolloutStrategyBenchmarkScenario.Create(sim, Scenario);
        search = new(sim);
        request = new(root, new(Iterations, MaxActions: 512L * Iterations), new HpEvaluator(), CaptureBest: true);
        var r = Run();
        if (r.CompletedIterations != r.RootActions.Sum(x => x.Visits) ||
            r.Wins + r.Losses != r.CompletedIterations || r.Actions > request.Limits.MaxActions)
            throw new InvalidOperationException("MCTS rollout weight accounting mismatch");
        if (Weight is 1 or 4)
        {
            var legacy = Weight == 1 ? search.Search(request) :
                search.SearchWithRolloutStrategy(request, RolloutStrategy.Weighted);
            if (r.Recommendation != legacy.Recommendation || r.MeanFitness != legacy.MeanFitness ||
                !r.RootActions.SequenceEqual(legacy.RootActions) || !r.BestPath.SequenceEqual(legacy.BestPath) ||
                r.BestFitness != legacy.BestFitness || r.CompletedIterations != legacy.CompletedIterations ||
                r.IncompleteIterations != legacy.IncompleteIterations || r.Nodes != legacy.Nodes ||
                r.Actions != legacy.Actions || r.Wins != legacy.Wins || r.Losses != legacy.Losses ||
                r.StopReason != legacy.StopReason)
                throw new InvalidOperationException("Reference weight changed deterministic search result");
        }
        Console.WriteLine($"MCTS rollout weight benchmark: {Scenario}, weight={Weight}, iterations={r.CompletedIterations}, actions={r.Actions}, wins={r.Wins}, losses={r.Losses}, incomplete={r.IncompleteIterations}, best={r.BestFitness:R}, stop={r.StopReason}");
    }

    [Benchmark]
    public MctsResult Run() => search.SearchWithRolloutWeight(request, Weight);
}
