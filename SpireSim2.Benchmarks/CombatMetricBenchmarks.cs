using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;

/// <summary>Isolate optional instrumentation dispatch cost. Counting sink is
/// allocation-free and does not model Workbench dictionary/history/display cost.
/// Compare unchanged Simulation/Replay/Rollout/MCTS suites vs 7.4 for disabled path.</summary>
[MemoryDiagnoser]
public class CombatMetricBenchmarks
{
    [Params("Strike", "EndTurn")]
    public string Decision { get; set; } = "";

    private sealed class CountingSink : ICombatMetricSink
    {
        public long Count;
        public void Record(in CombatMetric metric) => Count++;
    }

    private CombatSimulator disabled = null!, enabled = null!;
    private CombatState root = null!, working = null!;
    private CombatAction action;
    private CountingSink sink = null!;

    [GlobalSetup]
    public void Setup()
    {
        var data = StarterData.Create();
        disabled = new(data);
        sink = new();
        enabled = new(data, sink);
        root = StarterData.CreateScenario(42);
        disabled.StartCombat(root);
        action = Decision == "Strike"
            ? new(ActionType.PlayCard, root.CreateCard((int)CardId.Strike, PileType.Hand), root.EnemyIds[0])
            : new(ActionType.EndTurn);
        working = root.Clone();
        WithoutMetrics();
        WithCountingSink();
        Console.WriteLine($"Combat metric benchmark: {Decision}, metric events={sink.Count}");
    }

    [Benchmark(Baseline = true)]
    public CombatState WithoutMetrics()
    {
        working.CopyFrom(root);
        disabled.ApplyAction(working, action);
        return working;
    }

    [Benchmark]
    public CombatState WithCountingSink()
    {
        sink.Count = 0;
        working.CopyFrom(root);
        enabled.ApplyAction(working, action);
        return working;
    }
}
