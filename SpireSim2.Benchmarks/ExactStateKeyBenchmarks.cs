using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

[MemoryDiagnoser]
public class ExactStateKeyBenchmarks
{
    [Params(false, true)] public bool Pending { get; set; }
    private CombatState root = null!;
    private ExactStateKeyBuffer buffer = null!;

    [GlobalSetup]
    public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        root = InformationBenchmarkScenario.Create(sim, Pending);
        buffer = new();
        var key = buffer.CreateProbe(root);
        Console.WriteLine($"Exact state key: pending={Pending}, entities={root.EntityCount}, integers={key.Length}");
    }

    [Benchmark] public int Probe() => buffer.CreateProbe(root).GetHashCode();
    // Includes allocation/copy of the persistent payload, not dictionary entries.
    [Benchmark] public int[] Store() => buffer.CreateProbe(root).Tokens.ToArray();
}
