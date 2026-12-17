using BenchmarkDotNet.Attributes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class InformationBenchmarkScenario
{
    internal static CombatState Create(CombatSimulator sim, bool pending)
    {
        var root = new CombatState(50);
        root.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < 3; i++) root.CreateCreature(EntityType.Enemy, 0, 40);
        int pact = -1;
        foreach (var id in new[] { CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike,
            CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash, CardId.ShrugItOff,
            CardId.BurningPact, CardId.SwordBoomerang, CardId.FeelNoPain })
        {
            int card = root.CreateCard((int)id, PileType.Draw);
            if (id == CardId.BurningPact) pact = card;
        }
        root.ShuffleDrawPile();
        if (pending) { root.MoveCard(pact, PileType.None); root.MoveCard(pact, PileType.Draw); }
        sim.StartCombat(root);
        if (pending) sim.ApplyAction(root, new(ActionType.PlayCard, pact));
        if (!InformationKey.Supports(root) || pending != (root.PendingDecision.Type != DecisionType.None))
            throw new InvalidOperationException("Unexpected benchmark context");
        return root;
    }
}

[MemoryDiagnoser]
public class InformationPrimitiveBenchmarks
{
    [Params(false, true)] public bool Pending { get; set; }
    private CombatSimulator sim = null!;
    private CombatState root = null!;
    private CombatObservation observation = null!;
    private CompactInformationKeyBuffer buffer = null!;
    private WorldSamplingWorkspace sampler = null!;
    [GlobalSetup] public void Setup()
    {
        sim = new(StarterData.Create());
        root = InformationBenchmarkScenario.Create(sim, Pending);
        observation = new(sim, root);
        buffer = new();
        sampler = new();
        SampleReuse(); // prime the state and draw buffer outside the measurement
        var probe = buffer.CreateProbe(root);
        Console.WriteLine($"Information primitives: pending={Pending}, entities={root.EntityCount}, draw={observation.DrawCount}, keyChars={Key().Length}, compactInts={probe.Length}");
    }
    [Benchmark] public CombatObservation Observe() => new(sim, root);
    [Benchmark] public CombatState Sample() => observation.Sample(123);
    [Benchmark] public CombatState SampleReuse() => sampler.Sample(observation, 123);
    [Benchmark] public string Key() => InformationKey.Create(root);
    [Benchmark] public int KeyCompactProbe() => buffer.CreateProbe(root).GetHashCode();
    // Persist the same payload as Freeze(), returning the allocated array to BDN.
    [Benchmark] public int[] KeyCompactStore() => buffer.CreateProbe(root).Tokens.ToArray();
}

[MemoryDiagnoser]
public class InformationSearchBenchmarks
{
    [Params(false, true)] public bool Pending { get; set; }
    [Params(6000, 30000)] public int Iterations { get; set; }
    private InformationSetMonteCarloTreeSearch information = null!;
    private PimcSearch pimc = null!;
    private InformationSearchRequest informationRequest = null!;
    private InformationSearchRequest referenceRequest = null!;
    private InformationSearchRequest cloneRequest = null!;
    private PimcRequest pimcRequest = null!;
    [GlobalSetup] public void Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = InformationBenchmarkScenario.Create(sim, Pending);
        var observation = new CombatObservation(sim, root);
        information = new(sim); pimc = new(sim);
        var evaluator = new HpEvaluator();
        int worlds = Iterations == 6000 ? 15 : 5;
        informationRequest = new(observation, new(Iterations, MaxActions: 512L * Iterations), evaluator);
        cloneRequest = informationRequest with { SamplingMode = WorldSamplingMode.FreshClone };
        referenceRequest = cloneRequest with { KeyMode = InformationKeyMode.ReferenceString };
        pimcRequest = new(observation, worlds, new(Iterations / worlds, MaxActions: 512L * (Iterations / worlds)),
            evaluator, Aggregation: PimcAggregation.WorldMean);
        var i = Information(); var c = InformationClone(); var r = InformationString(); var p = WorldMean();
        CheckEqual(i, c); CheckEqual(c, r);
        Console.WriteLine($"Information string/compact and clone/reuse agree: pending={Pending}, budget={Iterations}");
        Console.WriteLine($"Information search: pending={Pending}, budget={Iterations}, iterations={i.CompletedIterations}, actions={i.Actions}, nodes={i.Nodes}, stop={i.StopReason}");
        Console.WriteLine($"WorldMean: pending={Pending}, budget={Iterations}, iterations={p.CompletedIterations}, actions={p.Actions}, worlds={p.CompleteWorlds}/{p.WorldsSearched}");
    }
    private static void CheckEqual(MctsResult i, MctsResult r)
    {
        if (i.Recommendation != r.Recommendation || i.MeanFitness != r.MeanFitness ||
            !i.RootActions.SequenceEqual(r.RootActions) || i.CompletedIterations != r.CompletedIterations ||
            i.IncompleteIterations != r.IncompleteIterations || i.Actions != r.Actions || i.Nodes != r.Nodes ||
            i.Wins != r.Wins || i.Losses != r.Losses || i.StopReason != r.StopReason)
            throw new InvalidOperationException("Key or sampling mode changed deterministic search result");
    }
    [Benchmark] public MctsResult Information() => information.Search(informationRequest);
    [Benchmark] public MctsResult InformationClone() => information.Search(cloneRequest);
    [Benchmark] public MctsResult InformationString() => information.Search(referenceRequest);
    [Benchmark] public PimcResult WorldMean() => pimc.Search(pimcRequest);
}
