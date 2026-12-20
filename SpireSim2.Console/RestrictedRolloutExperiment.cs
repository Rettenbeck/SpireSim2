using System.Diagnostics;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class RestrictedRolloutExperiment
{
    private static readonly int[] Weights = [1, 4, 8, 16];
    private readonly record struct Configuration(EvaluationMode Mode, int Worlds, string BudgetKind, int Budget)
    {
        public bool Information => Mode == EvaluationMode.InformationVisits;
        public int IterationsPerTree => BudgetKind == "Iterations" ? Budget / Worlds : 1_000_000;
        public TimeSpan? TimeLimit => BudgetKind == "Milliseconds" ? TimeSpan.FromMilliseconds(Budget) : null;
        public MctsLimits Limits => new(IterationsPerTree, MaxActions: 512L * IterationsPerTree,
            TimeLimit: Information ? TimeLimit : null);
        public TimeSpan? PimcTotalTimeLimit => Information ? null : TimeLimit;
    }

    private static IEnumerable<Configuration> Configurations(string kind, int budget, params int[] worlds)
    {
        foreach (int w in worlds)
        {
            if (kind == "Iterations" && budget % w != 0) throw new InvalidOperationException("Unequal iteration budget");
            yield return new(EvaluationMode.WorldMean, w, kind, budget);
        }
        yield return new(EvaluationMode.InformationVisits, 1, kind, budget);
    }

    private static IEnumerable<Configuration> SingleConfigs(bool quick)
    {
        foreach (var c in Configurations("Iterations", 600, quick ? new[] { 6, 15 } : new[] { 3, 6, 15 })) yield return c;
        if (!quick)
        {
            foreach (var c in Configurations("Iterations", 6000, 5, 15, 60)) yield return c;
            foreach (var c in Configurations("Iterations", 30000, 5, 60)) yield return c;
        }
        foreach (var c in Configurations("Milliseconds", 25, 5, 15)) yield return c;
        if (!quick)
            foreach (var c in Configurations("Milliseconds", 100, 5, 15)) yield return c;
    }

    private static IEnumerable<Configuration> PolicyConfigs(bool quick, bool extended)
    {
        if (extended)
        {
            foreach (var c in Configurations("Milliseconds", 100, 5, 15)) yield return c;
            yield break;
        }
        foreach (var c in Configurations("Iterations", 600, 6, 15)) yield return c;
        if (!quick)
            foreach (var c in Configurations("Iterations", 6000, 15, 60)) yield return c;
        foreach (var c in Configurations("Milliseconds", 25, 5, 15)) yield return c;
    }

    private static string Group(ulong world) => world < 66 ? "Known" : "Fresh";

    // Rotate/reverse the entire configuration x weight list, not just weights,
    // to reduce a fixed ordering advantage for either algorithm in time runs.
    private static IEnumerable<(Configuration Config, int Weight)> Order(IEnumerable<Configuration> configs, ulong key)
    {
        var pairs = configs.SelectMany(c => Weights.Select(w => (Config: c, Weight: w))).ToArray();
        int start = (int)(key % (ulong)pairs.Length);
        int step = key / (ulong)pairs.Length % 2 == 0 ? 1 : pairs.Length - 1;
        for (int i = 0; i < pairs.Length; i++) yield return pairs[(start + i * step) % pairs.Length];
    }

    // Only the observation, not the actual world, enters either search.
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        string path = "restricted-rollout-search" + (quick ? "-quick" : "") + ".csv";
        using var writer = new StreamWriter(path);
        writer.WriteLine("Scenario,WorldSeed,SeedGroup,SearchSeed,Mode,Trees,BudgetKind,Budget,IterationsPerTreeCap,Weight,Completed,Incomplete,Actions,Wins,Losses,WorldsSampled,WorldsCompleted,InformationNodes,RootActions,VisitedRootActions,RootActionsWithWinningSample,MissingCoverage,Recommendation,RecommendedMean,RecommendationVisits,StopReason,TimeExpired,SearchMs,ElapsedMs");
        var sim = new CombatSimulator(StarterData.Create()); var eval = new HpEvaluator();
        var pimc = new PimcSearch(sim); var ismcts = new InformationSetMonteCarloTreeSearch(sim);
        var configs = SingleConfigs(quick).ToArray();
        foreach (ulong world in quick ? new ulong[] { 50, 66 } : new ulong[] { 50, 51, 66, 67 })
        foreach (bool pending in new[] { false, true })
        {
            var root = InformationDiagnosticsExperiment.Create(sim, world, pending);
            string scenario = pending ? "DPending" : "DOpening";
            // Warm both algorithms/weights outside recorded time.
            var warm = new CombatObservation(sim, root);
            foreach (int w in Weights)
            {
                pimc.Search(new(warm, 2, new(32), eval, Aggregation: PimcAggregation.WorldMean) { RolloutWeight = w });
                ismcts.Search(new(warm, new(64), eval) { RolloutWeight = w });
            }
            foreach (ulong seed in quick ? new ulong[] { 123 } : new ulong[] { 123, 124 })
            foreach (var (config, weight) in Order(configs, world + seed + (pending ? 7UL : 0UL)))
            {
                var clock = Stopwatch.StartNew();
                var obs = new CombatObservation(sim, root);
                long completed, incomplete, actions, wins, losses, sampled, fullyCompleted, recommendationVisits;
                int nodes, visited, winning;
                bool missing, expired; string stop;
                double? mean; CombatAction? recommendation;
                TimeSpan elapsed;
                if (config.Information)
                {
                    var r = ismcts.Search(new(obs, config.Limits, eval, seed) { RolloutWeight = weight });
                    clock.Stop(); elapsed = r.Elapsed;
                    completed = r.CompletedIterations; incomplete = r.IncompleteIterations;
                    actions = r.Actions; wins = r.Wins; losses = r.Losses;
                    sampled = completed + incomplete; fullyCompleted = completed; nodes = r.Nodes;
                    visited = r.RootActions.Count(a => a.Visits > 0);
                    winning = r.RootActions.Count(a => a.MeanFitness is double m && m > -1);
                    missing = visited != obs.LegalActions.Length;
                    recommendation = r.Recommendation; mean = r.MeanFitness;
                    recommendationVisits = recommendation is CombatAction recommended ? r.RootActions.Single(x => x.Action == recommended).Visits : 0;
                    stop = r.StopReason.ToString(); expired = r.StopReason == MctsStopReason.TimeLimit;
                    if (!r.RootActions.Select(x => x.Action).SequenceEqual(obs.LegalActions.ToArray()) ||
                        r.RootActions.Sum(x => (long)x.Visits) != completed)
                        throw new InvalidOperationException("ISMCTS root accounting mismatch");
                }
                else
                {
                    var r = pimc.Search(new(obs, config.Worlds, config.Limits, eval, seed, PimcAggregation.WorldMean)
                    { RolloutWeight = weight, TotalTimeLimit = config.PimcTotalTimeLimit });
                    clock.Stop(); elapsed = r.Elapsed;
                    completed = r.CompletedIterations; incomplete = r.IncompleteIterations;
                    actions = r.Actions; wins = r.Wins; losses = r.Losses;
                    sampled = r.WorldsSearched; fullyCompleted = r.CompleteWorlds; nodes = 0;
                    visited = r.RootActions.Count(a => a.Visits > 0);
                    winning = r.RootActions.Count(a => a.MeanFitness is double m && m > -1);
                    missing = sampled != config.Worlds || r.RootActions.Any(a => a.SampledWorlds != config.Worlds);
                    recommendation = r.Recommendation;
                    mean = recommendation is CombatAction recommended ? r.RootActions.Single(x => x.Action == recommended).MeanFitness : null;
                    recommendationVisits = recommendation is CombatAction recommendedForVisits ? r.RootActions.Single(x => x.Action == recommendedForVisits).Visits : 0;
                    stop = r.CompleteWorlds == config.Worlds ? "IterationLimit" :
                        r.Cancelled ? "Cancelled" : "WorldBudgetStop";
                    expired = r.TotalTimeExpired;
                    if (!r.RootActions.Select(x => x.Action).SequenceEqual(obs.LegalActions.ToArray()) ||
                        r.RootActions.Sum(a => a.Visits) != completed ||
                        (recommendation.HasValue && missing) || fullyCompleted > sampled || sampled > config.Worlds)
                        throw new InvalidOperationException("PIMC root accounting mismatch");
                }
                if (completed != wins + losses || winning > visited ||
                    recommendation is CombatAction chosen && !sim.IsLegal(root, chosen))
                    throw new InvalidOperationException("Restricted search accounting mismatch");
                if (config.BudgetKind == "Iterations" && completed > config.Budget)
                    throw new InvalidOperationException("Fixed iteration budget exceeded");
                writer.WriteLine(FormattableString.Invariant($"{scenario},{world},{Group(world)},{seed},{config.Mode},{config.Worlds},{config.BudgetKind},{config.Budget},{config.IterationsPerTree},{weight},{completed},{incomplete},{actions},{wins},{losses},{sampled},{fullyCompleted},{nodes},{obs.LegalActions.Length},{visited},{winning},{missing},{MctsTranspositionExperiment.ActionKey(recommendation)},{mean:R},{recommendationVisits},{stop},{expired},{elapsed.TotalMilliseconds:R},{clock.Elapsed.TotalMilliseconds:R}"));
                writer.Flush();
                System.Console.WriteLine(FormattableString.Invariant($"Restricted rollout search: {scenario}, world={world}, seed={seed}, {config.Mode}/{config.Worlds}, {config.BudgetKind}={config.Budget}, weight={weight}, completed={completed}, wins={wins}, missing={missing}"));
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }

    public static void RunPolicy(string[] args)
    {
        bool quick = args.Contains("--quick"), extended = args.Contains("--extended");
        string path = "restricted-rollout-policy" + (extended ? "-extended" : "") + (quick ? "-quick" : "") + ".csv";
        using var writer = new StreamWriter(path);
        writer.WriteLine("Scenario,WorldSeed,SeedGroup,SearchSeed,Mode,Trees,BudgetKind,Budget,IterationsPerTreeCap,Weight,Outcome,Fitness,Hp,ActualActions,Turns,Searches,PendingSearches,WorldsSampled,WorldsCompleted,CompletedIterations,IncompleteIterations,SearchActions,MissingCoverage,BudgetStops,InformationNodes,WinningSamples,LosingSamples,SearchesWithoutWinningSample,FirstSearchWins,FirstSearchCompleted,TotalTimeExpiredSearches,SearchMs,ElapsedMs");
        var sim = new CombatSimulator(StarterData.Create()); var runner = new PimcPolicyEvaluation(sim);
        var configs = PolicyConfigs(quick, extended).ToArray();
        // 66–69 are new relative to the 6.3b.2 weight sweep. Use 0/1
        // SearchSeeds to allow deterministic overlap with historical 6.2c.2.
        foreach (string scenario in new[] { "C", "D" })
        foreach (ulong world in quick ? new ulong[] { 50, 66 } : new ulong[] { 50, 51, 52, 53, 66, 67, 68, 69 })
        {
            var root = RolloutStrategyExperiment.Create(sim, scenario, world);
            foreach (int weight in Weights)
            {
                var warm = new MctsLimits(32, MaxActions: 512L * 32);
                runner.RunRestricted(root, EvaluationMode.WorldMean, 2, warm, 123, weight, maxActions: 1);
                runner.RunRestricted(root, EvaluationMode.InformationVisits, 1, warm, 123, weight, maxActions: 1);
            }
            foreach (ulong seed in quick ? new ulong[] { 0 } : new ulong[] { 0, 1 })
            foreach (var (config, weight) in Order(configs, world + 7 * seed + (scenario == "D" ? 11UL : 0UL)))
            {
                var r = runner.RunRestricted(root, config.Mode, config.Worlds, config.Limits, seed, weight, config.PimcTotalTimeLimit);
                if (r.CompletedIterations != r.WinningSamples + r.LosingSamples ||
                    r.Searches != r.Actions + (r.Outcome == PolicyOutcome.MissingRecommendation ? 1 : 0) ||
                    (r.Outcome is PolicyOutcome.Victory or PolicyOutcome.Defeat) != r.Fitness.HasValue)
                    throw new InvalidOperationException("Restricted policy accounting mismatch");
                if (config.BudgetKind == "Iterations" && r.CompletedIterations > (long)r.Searches * config.Budget)
                    throw new InvalidOperationException("Fixed policy iteration budget exceeded");
                writer.WriteLine(FormattableString.Invariant($"{scenario},{world},{Group(world)},{seed},{config.Mode},{config.Worlds},{config.BudgetKind},{config.Budget},{config.IterationsPerTree},{weight},{r.Outcome},{r.Fitness:R},{r.Hp},{r.Actions},{r.Turns},{r.Searches},{r.PendingSearches},{r.WorldsSearched},{r.CompleteWorlds},{r.CompletedIterations},{r.IncompleteIterations},{r.SearchActions},{r.MissingCoverage},{r.BudgetStops},{r.InformationNodes},{r.WinningSamples},{r.LosingSamples},{r.SearchesWithoutWinningSample},{r.FirstSearchWins},{r.FirstSearchCompleted},{r.TotalTimeExpiredSearches},{r.SearchTime.TotalMilliseconds:R},{r.Elapsed.TotalMilliseconds:R}"));
                writer.Flush();
                System.Console.WriteLine($"Restricted rollout policy: {scenario}, world={world}, seed={seed}, {config.Mode}/{config.Worlds}, {config.BudgetKind}={config.Budget}, weight={weight}, {r.Outcome}, HP={r.Hp}");
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }
}
