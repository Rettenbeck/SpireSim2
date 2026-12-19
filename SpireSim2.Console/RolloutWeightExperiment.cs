using System.Diagnostics;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class RolloutWeightExperiment
{
    private static readonly int[] Weights = [1, 2, 4, 8, 16];

    // Rotate and reverse order across paired configurations to reduce
    // order effects. Wall-clock runs remain cooperative and noisy.
    private static IEnumerable<int> Order(ulong key)
    {
        int start = (int)(key % (ulong)Weights.Length);
        int step = (key / (ulong)Weights.Length) % 2 == 0 ? 1 : Weights.Length - 1;
        for (int i = 0; i < Weights.Length; i++)
            yield return Weights[(start + i * step) % Weights.Length];
    }

    private static IEnumerable<ulong> Worlds(bool quick)
        => quick ? new ulong[] { 50, 58 } : Enumerable.Range(50, 16).Select(i => (ulong)i);

    private static string SeedGroup(ulong worldSeed) => worldSeed < 58 ? "Known" : "Fresh";

    private static MctsResult Search(MonteCarloTreeSearch search, MctsRequest request, int weight)
        => search.SearchWithRolloutWeight(request, weight);

    // Direct rollouts, exact small root-action oracle, then full search. The
    // latter two compare only the old deterministic TREE algorithm, with
    // only the voluntary EndTurn weight varied inside rollout; no information or transposition changes.
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        string suffix = quick ? "-quick" : "";
        var sim = new CombatSimulator(StarterData.Create());
        var eval = new HpEvaluator();
        var search = new MonteCarloTreeSearch(sim);
        RunDirect(sim, eval, quick, suffix);
        RunQuality(sim, search, eval, quick, suffix);
        RunSearch(sim, search, eval, quick, suffix);
    }

    private static void RunDirect(CombatSimulator sim, ITerminalEvaluator eval, bool quick, string suffix)
    {
        using var writer = new StreamWriter($"rollout-weight-direct{suffix}.csv");
        writer.WriteLine("Scenario,WorldSeed,SeedGroup,Weight,SampleSeedStart,Samples,Wins,Losses,Incomplete,FitnessSum,HpSum,WinHpSum,Actions,Turns,ElapsedMs");
        int samples = quick ? 64 : 1024;
        foreach (string scenario in quick ? new[] { "A", "D", "DPending" } : new[] { "A", "B", "C", "D", "DPending" })
        foreach (ulong worldSeed in Worlds(quick))
        {
            var root = RolloutStrategyExperiment.Create(sim, scenario, worldSeed);
            int maxHp = root.Creature(root.PlayerId).MaxHp;
            foreach (int weight in Order(worldSeed))
            {
                var rollout = new RandomRollout(sim, weight);
                for (ulong i = 0; i < 32; i++)
                {
                    var warmRng = new Pcg32(100_000UL + i, 17);
                    rollout.Run(root, eval, maxHp, ref warmRng);
                }
                int wins = 0, losses = 0, incomplete = 0;
                long actions = 0, turns = 0, hp = 0, winHp = 0;
                double fitness = 0;
                var clock = Stopwatch.StartNew();
                // Each sample has an independent seed. Altered RNG consumption
                // inside one trajectory never shifts subsequent sample seeds.
                for (ulong sample = 0; sample < (ulong)samples; sample++)
                {
                    var rng = new Pcg32(sample, 17);
                    var r = rollout.Run(root, eval, maxHp, ref rng);
                    if (r.Status == RolloutStatus.Victory) { wins++; winHp += r.RemainingHp; }
                    else if (r.Status == RolloutStatus.Defeat) losses++;
                    else if (r.Status == RolloutStatus.ActionLimit) incomplete++;
                    else throw new InvalidOperationException("Unexpected standalone rollout cancellation");
                    if ((r.Status is RolloutStatus.Victory or RolloutStatus.Defeat) != r.Fitness.HasValue || r.Actions > 512)
                        throw new InvalidOperationException("Rollout accounting mismatch");
                    fitness += r.Fitness ?? 0; // sum over completed only
                    hp += r.RemainingHp; actions += r.Actions; turns += r.Turns;
                }
                clock.Stop();
                writer.WriteLine(FormattableString.Invariant($"{scenario},{worldSeed},{SeedGroup(worldSeed)},{weight},0,{samples},{wins},{losses},{incomplete},{fitness:R},{hp},{winHp},{actions},{turns},{clock.Elapsed.TotalMilliseconds:R}"));
                writer.Flush();
                System.Console.WriteLine(FormattableString.Invariant($"Rollout weight: {scenario}, world={worldSeed}, weight={weight}, wins={wins}/{samples}, incomplete={incomplete}, actions={actions}"));
            }
        }
        System.Console.WriteLine($"CSV: rollout-weight-direct{suffix}.csv");
    }

    private static void RunQuality(CombatSimulator sim, MonteCarloTreeSearch search, ITerminalEvaluator eval, bool quick, string suffix)
    {
        using var writer = new StreamWriter($"rollout-weight-quality{suffix}.csv");
        writer.WriteLine("Scenario,SearchSeed,Budget,Weight,OptimalFitness,RecommendedFitness,Regret,Optimal,Recommendation,BestFitness,Completed,Incomplete,Actions,Nodes,StopReason,ElapsedMs");
        foreach (var (name, root) in new[] { ("Small", MctsTranspositionExperiment.Small(sim)), ("ProvenWin", DfsTranspositionExperiment.ProvenWin(sim)) })
        {
            var dfs = new DepthFirstSearch(sim);
            var actions = new CombatAction[sim.GetLegalActions(root, Span<CombatAction>.Empty)];
            sim.GetLegalActions(root, actions);
            var values = new Dictionary<CombatAction, double>();
            foreach (var action in actions)
            {
                var child = root.Clone(); sim.ApplyAction(child, action);
                // No max-HP changes in these tiny verified fixtures.
                var exact = dfs.SearchWithTranspositions(new(child, new(16, 100_000), eval)).Result;
                if (exact.Status != SearchStatus.Optimal || !exact.Fitness.HasValue)
                    throw new InvalidOperationException("Oracle branch not proven");
                values.Add(action, exact.Fitness.Value);
            }
            double optimum = values.Values.Max();
            foreach (int weight in Weights)
                Search(search, new(root, new(32), eval, CaptureBest: true), weight);
            foreach (int budget in quick ? new[] { 10, 100 } : new[] { 10, 100, 600, 3000 })
            foreach (ulong seed in Enumerable.Range(0, quick ? 2 : 16).Select(i => (ulong)i))
            {
                var req = new MctsRequest(root, MctsTranspositionExperiment.Limits("Iterations", budget), eval, seed, CaptureBest: true);
                foreach (int weight in Order(seed))
                {
                    var r = Search(search, req, weight);
                    MctsTranspositionExperiment.Check(sim, req, r, null);
                    double? recommended = r.Recommendation is CombatAction action ? values[action] : null;
                    double? regret = recommended.HasValue ? optimum - recommended.Value : null;
                    if (r.BestFitness is double observedBest && observedBest > optimum)
                        throw new InvalidOperationException("Best path exceeds exact optimum");
                    writer.WriteLine(FormattableString.Invariant($"{name},{seed},{budget},{weight},{optimum:R},{recommended:R},{regret:R},{regret == 0},{MctsTranspositionExperiment.ActionKey(r.Recommendation)},{r.BestFitness:R},{r.CompletedIterations},{r.IncompleteIterations},{r.Actions},{r.Nodes},{r.StopReason},{r.Elapsed.TotalMilliseconds:R}"));
                }
            }
            writer.Flush();
            System.Console.WriteLine($"Weight oracle: {name}, optimum={optimum}");
        }
        System.Console.WriteLine($"CSV: rollout-weight-quality{suffix}.csv");
    }

    private static void RunSearch(CombatSimulator sim, MonteCarloTreeSearch search, ITerminalEvaluator eval, bool quick, string suffix)
    {
        using var writer = new StreamWriter($"rollout-weight-search{suffix}.csv");
        writer.WriteLine("Scenario,WorldSeed,SeedGroup,SearchSeed,BudgetKind,Budget,Weight,Completed,Incomplete,Nodes,Actions,Wins,Losses,StopReason,Recommendation,MeanFitness,BestFitness,BestPathLength,RootActions,VisitedRootActions,RootActionsWithWinningSample,RecommendationVisits,ElapsedMs");
        foreach (ulong worldSeed in quick ? new ulong[] { 50, 58 } : new ulong[] { 50, 51, 58, 59 })
        foreach (bool pending in new[] { false, true })
        {
            string scenario = pending ? "DPending" : "DOpening";
            var root = InformationDiagnosticsExperiment.Create(sim, worldSeed, pending);
            foreach (int weight in Weights)
                Search(search, new(root, new(64), eval, 123, CaptureBest: true), weight);
            foreach (var (kind, budget) in quick
                ? new[] { ("Iterations", 100), ("Milliseconds", 25) }
                : new[] { ("Iterations", 100), ("Iterations", 600), ("Iterations", 6000),
                          ("Milliseconds", 25), ("Milliseconds", 100) })
            foreach (ulong seed in quick ? new ulong[] { 123 } : new ulong[] { 123, 124 })
            {
                var req = new MctsRequest(root, MctsTranspositionExperiment.Limits(kind, budget), eval, seed, CaptureBest: true);
                foreach (int weight in Order(worldSeed + seed + (ulong)budget + (pending ? 5UL : 0UL)))
                {
                    var r = Search(search, req, weight);
                    MctsTranspositionExperiment.Check(sim, req, r, null);
                    writer.WriteLine(FormattableString.Invariant($"{scenario},{worldSeed},{SeedGroup(worldSeed)},{seed},{kind},{budget},{weight},{r.CompletedIterations},{r.IncompleteIterations},{r.Nodes},{r.Actions},{r.Wins},{r.Losses},{r.StopReason},{MctsTranspositionExperiment.ActionKey(r.Recommendation)},{r.MeanFitness:R},{r.BestFitness:R},{r.BestPath.Length},{r.RootActions.Length},{r.RootActions.Count(a => a.Visits > 0)},{r.RootActions.Count(a => a.MeanFitness is double mean && mean > -1)},{(r.Recommendation is CombatAction ra ? r.RootActions.Single(a => a.Action == ra).Visits : 0)},{r.Elapsed.TotalMilliseconds:R}"));
                    writer.Flush();
                    System.Console.WriteLine(FormattableString.Invariant($"Weight search: {scenario}, world={worldSeed}, seed={seed}, {kind}={budget}, weight={weight}, completed={r.CompletedIterations}, wins={r.Wins}, best={r.BestFitness:R}"));
                }
            }
        }
        System.Console.WriteLine($"CSV: rollout-weight-search{suffix}.csv");
    }

    // Privileged full-combat measurement: no incumbent execution, no retained
    // tree, identical per-decision seed stream by decision ordinal. Time
    // limits cooperative; combat length and number of searches can differ.
    public static void RunPolicy(string[] args)
    {
        bool quick = args.Contains("--quick");
        bool extended = args.Contains("--extended");
        string path = "rollout-weight-policy" + (extended ? "-extended" : "") + (quick ? "-quick" : "") + ".csv";
        var budgets = extended
            ? new[] { ("Iterations", 6000), ("Milliseconds", 100) }
            : quick ? new[] { ("Iterations", 100), ("Milliseconds", 25) }
                    : new[] { ("Iterations", 100), ("Iterations", 600), ("Milliseconds", 25) };
        using var writer = new StreamWriter(path);
        writer.WriteLine("Scenario,WorldSeed,SeedGroup,SearchSeed,BudgetKind,Budget,Weight,Outcome,Fitness,Hp,ActualActions,Turns,Searches,SearchActions,CompletedIterations,IncompleteIterations,BudgetStops,MissingRecommendation,WinningSamples,SearchesWithoutWinningSample,FirstSearchWins,FirstSearchCompleted,SearchMs,ElapsedMs");
        var sim = new CombatSimulator(StarterData.Create());
        var eval = new HpEvaluator();
        var search = new MonteCarloTreeSearch(sim);
        foreach (string scenario in new[] { "C", "D" })
        foreach (ulong worldSeed in Worlds(quick))
        {
            var root = RolloutStrategyExperiment.Create(sim, scenario, worldSeed);
            foreach (int weight in Weights) Search(search, new(root, new(32), eval), weight);
            foreach (ulong seed in quick ? new ulong[] { 123 } : new ulong[] { 123, 124 })
            foreach (var (kind, budget) in budgets)
            foreach (int weight in Order(worldSeed + seed + (ulong)budget + (scenario == "D" ? 5UL : 0UL)))
            {
                var clock = Stopwatch.StartNew();
                var state = root.Clone();
                int maxHp = root.Creature(root.PlayerId).MaxHp;
                var rng = new Pcg32(seed, 17);
                long searches = 0, actions = 0, completed = 0, incomplete = 0, stops = 0;
                long winningSamples = 0, searchesWithoutWin = 0;
                int actual = 0, firstWins = 0, firstCompleted = 0;
                TimeSpan searchTime = TimeSpan.Zero;
                bool missing = false;
                var limits = MctsTranspositionExperiment.Limits(kind, budget);
                while (state.Outcome == CombatOutcome.Ongoing && actual < 512)
                {
                    ulong decisionSeed = ((ulong)rng.NextUInt() << 32) | rng.NextUInt();
                    var req = new MctsRequest(state, limits, eval, decisionSeed);
                    var r = Search(search, req, weight);
                    MctsTranspositionExperiment.Check(sim, req, r, null);
                    if (searches == 0) { firstWins = r.Wins; firstCompleted = r.CompletedIterations; }
                    winningSamples += r.Wins;
                    if (r.Wins == 0) searchesWithoutWin++;
                    searches++; actions += r.Actions; completed += r.CompletedIterations; incomplete += r.IncompleteIterations;
                    if (r.StopReason != MctsStopReason.IterationLimit) stops++;
                    searchTime += r.Elapsed;
                    if (r.Recommendation is not CombatAction action) { missing = true; break; }
                    sim.ApplyAction(state, action);
                    actual++;
                }
                var outcome = state.Outcome switch
                {
                    CombatOutcome.Victory => PolicyOutcome.Victory,
                    CombatOutcome.Defeat => PolicyOutcome.Defeat,
                    _ => missing ? PolicyOutcome.MissingRecommendation : PolicyOutcome.ActionLimit
                };
                double? fitness = state.Outcome == CombatOutcome.Ongoing ? null : eval.Evaluate(state, maxHp);
                writer.WriteLine(FormattableString.Invariant($"{scenario},{worldSeed},{SeedGroup(worldSeed)},{seed},{kind},{budget},{weight},{outcome},{fitness:R},{state.Creature(state.PlayerId).Hp},{actual},{state.Turn - root.Turn},{searches},{actions},{completed},{incomplete},{stops},{missing},{winningSamples},{searchesWithoutWin},{firstWins},{firstCompleted},{searchTime.TotalMilliseconds:R},{clock.Elapsed.TotalMilliseconds:R}"));
                writer.Flush();
                System.Console.WriteLine(FormattableString.Invariant($"Weight policy: {scenario}, world={worldSeed}, seed={seed}, {kind}={budget}, weight={weight}, {outcome}, fitness={fitness:R}, searches={searches}"));
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }
}
