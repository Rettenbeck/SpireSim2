using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

[MemoryDiagnoser]
public class MctsBenchmarks
{
    [Params(1, 3)] public int Enemies { get; set; }
    [Params(600, 10000)] public int Iterations { get; set; }
    private MonteCarloTreeSearch search = null!;
    private MctsRequest request = null!;
    [GlobalSetup] public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < Enemies; i++) root.CreateCreature(EntityType.Enemy, 0, 40);
        CardId[] deck = [CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike, CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash, CardId.ShrugItOff, CardId.BurningPact, CardId.SwordBoomerang, CardId.FeelNoPain];
        foreach (var id in deck) root.CreateCard((int)id, PileType.Draw);
        root.ShuffleDrawPile(); sim.StartCombat(root);
        search = new(sim); request = new(root, new(Iterations), new HpEvaluator());
        var r = Run();
        Console.WriteLine($"MCTS: enemies={Enemies}, budget={Iterations}, completed={r.CompletedIterations}, incomplete={r.IncompleteIterations}, nodes={r.Nodes}, actions={r.Actions}, wins={r.Wins}, losses={r.Losses}, stop={r.StopReason}, recommendation={r.Recommendation}, mean={r.MeanFitness}");
        foreach (var a in r.RootActions) Console.WriteLine($"MCTS root: {a.Action}, visits={a.Visits}, mean={a.MeanFitness}");
    }
    [Benchmark] public MctsResult Run() => search.Search(request);
}
