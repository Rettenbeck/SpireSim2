using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

[MemoryDiagnoser]
public class DfsTranspositionBenchmarks
{
    // TargetSwap8 is a high-duplication bounded search; DOpening4/6 include
    // realistic duplication and the cost of unsuccessful lookups. Depth 6
    // has a 250k action cap; setup reports if the bound is incomplete.
    [Params("TargetSwap4", "TargetSwap8", "DOpening4", "DOpening6")]
    public string Scenario { get; set; } = null!;
    private DepthFirstSearch dfs = null!;
    private SearchRequest request = null!;

    [GlobalSetup]
    public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        bool targetSwap = Scenario.StartsWith("TargetSwap", StringComparison.Ordinal);
        int depth = Scenario[^1] - '0';
        CombatState root;
        if (targetSwap)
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
        else root = InformationBenchmarkScenario.Create(sim, false);
        dfs = new(sim);
        request = new(root, new(depth, depth == 6 ? 250_000 : 50_000), new HpEvaluator());
        var a = Plain();
        var report = Transpositions();
        var b = report.Result;
        if (!a.BudgetStopped && (b.BudgetStopped || a.Fitness != b.Fitness || a.Status != b.Status ||
            !a.Path.SequenceEqual(b.Path) || b.Actions > a.Actions ||
            (a.DepthCutoffs > 0) != (b.DepthCutoffs > 0)))
            throw new InvalidOperationException("Completed bounded DFS disagrees with table");
        if (a.Fitness.HasValue && (!b.Fitness.HasValue || b.Fitness.Value < a.Fitness.Value))
            throw new InvalidOperationException("Table returned worse incumbent");
        Console.WriteLine($"DFS benchmark: {Scenario}, actions={a.Actions}/{b.Actions}, hits={report.Table.Hits}/{report.Table.Lookups}, status={a.Status}/{b.Status}, budgetStopped={a.BudgetStopped}/{b.BudgetStopped}");
    }

    [Benchmark(Baseline = true)] public SearchResult Plain() => dfs.Search(request);
    [Benchmark] public DfsTranspositionReport Transpositions() => dfs.SearchWithTranspositions(request);
}
