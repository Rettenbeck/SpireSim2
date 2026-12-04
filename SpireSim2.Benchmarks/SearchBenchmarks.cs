using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

[MemoryDiagnoser]
public class SearchBenchmarks
{
    [Params(2,4)] public int Depth {get;set;}
    private DepthFirstSearch search = null!;
    private SearchRequest request = null!;
    [GlobalSetup] public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(42);
        s.CreateCreature(EntityType.Player,0,12);
        s.CreateCreature(EntityType.Enemy,0,12);
        sim.StartCombat(s);
        for(int i=0;i<2;i++) s.CreateCard((int)CardId.Strike,PileType.Hand);
        s.CreateCard((int)CardId.Defend,PileType.Hand);
        search = new(sim); request = new(s,new(Depth,100000),new HpEvaluator());
        var r = Run();
        System.Console.WriteLine($"Search: depth={Depth}, nodes={r.Nodes}, actions={r.Actions}, terminals={r.TerminalNodes}, cutoffs={r.DepthCutoffs}, status={r.Status}, fitness={r.Fitness}");
    }
    [Benchmark] public SearchResult Run() => search.Search(request);
}
