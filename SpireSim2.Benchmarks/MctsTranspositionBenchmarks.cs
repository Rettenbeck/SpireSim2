using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

[MemoryDiagnoser]
public class MctsTranspositionBenchmarks
{
    [Params("TargetSwap", "DOpening", "DPending")] public string Scenario { get; set; } = null!;
    [Params(6000, 30000)] public int Iterations { get; set; }
    private MonteCarloTreeSearch search = null!;
    private MctsRequest request = null!;

    [GlobalSetup]
    public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        CombatState root;
        if (Scenario == "TargetSwap")
        {
            root = new(42);
            root.CreateCreature(EntityType.Player, 0, 12);
            root.CreateCreature(EntityType.Enemy, 0, 24);
            root.CreateCreature(EntityType.Enemy, 0, 24);
            sim.StartCombat(root);
            root.CreateCard((int)CardId.Strike, PileType.Hand);
            root.CreateCard((int)CardId.Strike, PileType.Hand);
            root.CreateCard((int)CardId.Defend, PileType.Hand);
        }
        else root = InformationBenchmarkScenario.Create(sim, Scenario == "DPending");
        search = new(sim);
        request = new(root, new(Iterations, MaxActions: 512L * Iterations), new HpEvaluator(), CaptureBest: true);
        var t = Tree(); var g = Graph();
        if (g.Result.CompletedIterations != g.Result.RootActions.Sum(a => a.Visits) ||
            g.Result.Actions != g.Graph.TreeActions + g.Graph.RolloutActions ||
            g.Graph.StateNodes - 1 + g.Graph.KeyHits != g.Graph.LinkedEdges ||
            t.CompletedIterations != t.RootActions.Sum(a => a.Visits))
            throw new InvalidOperationException("MCTS accounting mismatch");
        Console.WriteLine($"MCTS graph benchmark: {Scenario}, budget={Iterations}, iterations={t.CompletedIterations}/{g.Result.CompletedIterations}, actions={t.Actions}/{g.Result.Actions}, treeAllocated={t.Nodes}, graphReached={g.Graph.StateNodes}, hits={g.Graph.KeyHits}/{g.Graph.KeyLookups}, best={t.BestFitness}/{g.Result.BestFitness}");
    }
    [Benchmark(Baseline = true)] public MctsResult Tree() => search.Search(request);
    [Benchmark] public MctsTranspositionReport Graph() => search.SearchWithTranspositions(request);
}
