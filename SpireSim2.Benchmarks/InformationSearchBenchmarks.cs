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
    [GlobalSetup] public void Setup()
    {
        sim = new(StarterData.Create());
        root = InformationBenchmarkScenario.Create(sim, Pending);
        observation = new(sim, root);
        Console.WriteLine($"Information primitives: pending={Pending}, entities={root.EntityCount}, draw={observation.DrawCount}, keyChars={Key().Length}");
    }
    [Benchmark] public CombatObservation Observe() => new(sim, root);
    [Benchmark] public CombatState Sample() => observation.Sample(123);
    [Benchmark] public string Key() => InformationKey.Create(root);
}

[MemoryDiagnoser]
public class InformationSearchBenchmarks
{
    [Params(false, true)] public bool Pending { get; set; }
    [Params(6000, 30000)] public int Iterations { get; set; }
    private InformationSetMonteCarloTreeSearch information = null!;
    private PimcSearch pimc = null!;
    private InformationSearchRequest informationRequest = null!;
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
        pimcRequest = new(observation, worlds, new(Iterations / worlds, MaxActions: 512L * (Iterations / worlds)),
            evaluator, Aggregation: PimcAggregation.WorldMean);
        var i = Information(); var p = WorldMean();
        Console.WriteLine($"Information search: pending={Pending}, budget={Iterations}, iterations={i.CompletedIterations}, actions={i.Actions}, nodes={i.Nodes}, stop={i.StopReason}");
        Console.WriteLine($"WorldMean: pending={Pending}, budget={Iterations}, iterations={p.CompletedIterations}, actions={p.Actions}, worlds={p.CompleteWorlds}/{p.WorldsSearched}");
    }
    [Benchmark] public MctsResult Information() => information.Search(informationRequest);
    [Benchmark] public PimcResult WorldMean() => pimc.Search(pimcRequest);
}
