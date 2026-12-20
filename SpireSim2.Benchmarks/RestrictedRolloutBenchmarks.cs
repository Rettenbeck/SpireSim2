using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

[MemoryDiagnoser]
public class RestrictedRolloutBenchmarks
{
    [Params(false, true)] public bool Pending { get; set; }
    [Params(600, 6000)] public int Iterations { get; set; }
    [Params(1, 4, 8, 16)] public int Weight { get; set; }
    private PimcSearch pimc = null!;
    private InformationSetMonteCarloTreeSearch ismcts = null!;
    private PimcRequest pimcRequest = null!;
    private InformationSearchRequest informationRequest = null!;

    [GlobalSetup]
    public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = InformationBenchmarkScenario.Create(sim, Pending);
        var obs = new CombatObservation(sim, root); var eval = new HpEvaluator();
        pimc = new(sim); ismcts = new(sim);
        int worlds = Iterations == 600 ? 6 : 15;
        int perWorld = Iterations / worlds;
        pimcRequest = new(obs, worlds, new(perWorld, MaxActions: 512L * perWorld), eval,
            Aggregation: PimcAggregation.WorldMean) { RolloutWeight = Weight };
        informationRequest = new(obs, new(Iterations, MaxActions: 512L * Iterations), eval) { RolloutWeight = Weight };
        var p = WorldMean(); var i = InformationVisits();
        if (p.CompletedIterations != Iterations || p.Wins + p.Losses != p.CompletedIterations ||
            p.RootActions.Sum(a => a.Visits) != p.CompletedIterations || p.CompleteWorlds != worlds ||
            p.IncompleteIterations != 0 || p.Recommendation == null ||
            i.CompletedIterations != Iterations || i.Wins + i.Losses != i.CompletedIterations ||
            i.RootActions.Sum(a => a.Visits) != i.CompletedIterations || i.IncompleteIterations != 0 ||
            i.Recommendation == null)
            throw new InvalidOperationException("Restricted rollouts benchmark accounting mismatch");
        if (Weight == 1)
        {
            var legacy = pimc.Search(new(obs, worlds, pimcRequest.Limits, eval, Aggregation: PimcAggregation.WorldMean));
            if (!legacy.RootActions.SequenceEqual(p.RootActions) ||
                (legacy with { RootActions = p.RootActions, Elapsed = TimeSpan.Zero }) != (p with { Elapsed = TimeSpan.Zero }))
                throw new InvalidOperationException("Uniform PIMC changed");
            var reference = ismcts.Search(new(obs, informationRequest.Limits, eval));
            if (!reference.RootActions.SequenceEqual(i.RootActions) || !reference.BestPath.SequenceEqual(i.BestPath) ||
                (reference with { RootActions = i.RootActions, BestPath = i.BestPath, Elapsed = TimeSpan.Zero }) != (i with { Elapsed = TimeSpan.Zero }))
                throw new InvalidOperationException("Uniform ISMCTS changed");
        }
        Console.WriteLine($"Restricted rollout benchmark: WorldMean, pending={Pending}, budget={Iterations}, worlds={worlds}, weight={Weight}, iterations={p.CompletedIterations}, actions={p.Actions}, wins={p.Wins}, losses={p.Losses}, incomplete={p.IncompleteIterations}");
        Console.WriteLine($"Restricted rollout benchmark: InformationVisits, pending={Pending}, budget={Iterations}, worlds=1, weight={Weight}, iterations={i.CompletedIterations}, actions={i.Actions}, wins={i.Wins}, losses={i.Losses}, incomplete={i.IncompleteIterations}, nodes={i.Nodes}");
    }

    [Benchmark] public PimcResult WorldMean() => pimc.Search(pimcRequest);
    [Benchmark] public MctsResult InformationVisits() => ismcts.Search(informationRequest);
}
