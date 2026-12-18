using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class MctsTranspositionExperiment
{
    internal static string ActionKey(CombatAction? a) => a is CombatAction v ? $"{v.Type}:{v.CardId}:{v.TargetId}" : "";

    internal static MctsLimits Limits(string mode, int budget) => mode == "Iterations"
        ? new(budget, MaxActions: 512L * budget)
        : new(1_000_000, MaxActions: 512_000_000, TimeLimit: TimeSpan.FromMilliseconds(budget));

    // Fixed-world perfect-information experiments. Paired seeds/settings,
    // tree vs graph, no state retained between decisions or worlds.
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        string suffix = quick ? "-quick" : "";
        var sim = new CombatSimulator(StarterData.Create());
        var search = new MonteCarloTreeSearch(sim);
        var eval = new HpEvaluator();
        using var quality = new StreamWriter($"mcts-transpositions-quality{suffix}.csv");
        quality.WriteLine("Scenario,SearchSeed,Budget,Mode,OptimalFitness,RecommendedFitness,Regret,Optimal,Recommendation,BestFitness,Completed,Incomplete,Actions,Nodes,StopReason,ElapsedMs,Hits");
        var oracleRoots = new[] { ("Small", Small(sim)), ("ProvenWin", DfsTranspositionExperiment.ProvenWin(sim)) };
        foreach (var (name, root) in oracleRoots)
        {
            var dfs = new DepthFirstSearch(sim);
            var actions = new CombatAction[sim.GetLegalActions(root, Span<CombatAction>.Empty)];
            sim.GetLegalActions(root, actions);
            var values = new Dictionary<CombatAction, double>();
            foreach (var a in actions)
            {
                var child = root.Clone();
                sim.ApplyAction(child, a);
                var exact = dfs.SearchWithTranspositions(new(child, new(16, 100_000), eval)).Result;
                if (exact.Status != SearchStatus.Optimal || !exact.Fitness.HasValue)
                    throw new InvalidOperationException("Oracle branch not proven");
                values.Add(a, exact.Fitness.Value);
            }
            double optimum = values.Values.Max();
            // The tiny oracle fixtures do not change max HP, so branch-root
            // and original-root normalization agree.
            foreach (int budget in quick ? new[] { 100 } : new[] { 10, 100, 600, 3000 })
            foreach (ulong seed in Enumerable.Range(0, quick ? 2 : 16).Select(i => (ulong)i))
            {
                var req = new MctsRequest(root, Limits("Iterations", budget), eval, seed, CaptureBest: true);
                foreach (bool graph in Order(seed))
                {
                    var (r, g) = RunSearch(search, req, graph);
                    Check(sim, req, r, g);
                    double? recommended = r.Recommendation is CombatAction a ? values[a] : null;
                    double? regret = recommended.HasValue ? optimum - recommended.Value : null;
                    if (r.BestFitness is double observedBest && observedBest > optimum) throw new InvalidOperationException("Best path exceeds exact optimum");
                    quality.WriteLine(FormattableString.Invariant($"{name},{seed},{budget},{(graph ? "Graph" : "Tree")},{optimum:R},{recommended:R},{regret:R},{regret == 0},{ActionKey(r.Recommendation)},{r.BestFitness:R},{r.CompletedIterations},{r.IncompleteIterations},{r.Actions},{r.Nodes},{r.StopReason},{r.Elapsed.TotalMilliseconds:R},{g?.KeyHits}"));
                }
            }
            quality.Flush();
            System.Console.WriteLine($"MCTS oracle: {name}, optimum={optimum}");
        }

        using var summary = new StreamWriter($"mcts-transpositions-search{suffix}.csv");
        summary.WriteLine("Scenario,WorldSeed,SearchSeed,BudgetKind,Budget,Mode,Completed,Incomplete,Nodes,Actions,Wins,Losses,StopReason,Recommendation,MeanFitness,BestFitness,BestPathLength,ElapsedMs,ExpandedNodes,AllocatedEdges,LinkedEdges,KeyLookups,KeyHits,TableEntries,UnindexedNodes,SharedNodes,MaxIncomingEdges,StoredKeyIntegers,TreeActions,RolloutActions,RolloutCalls,NodeVisits,EdgeVisits");
        var fixtures = new List<(string Name, ulong Seed, CombatState Root)>
        {
            ("TargetSwap", 42, ExactStateExperiment.TargetSwap(sim))
        };
        if (!quick)
        {
            foreach (ulong seed in new ulong[] { 50, 51 })
            {
                fixtures.Add(("DOpening", seed, InformationDiagnosticsExperiment.Create(sim, seed, false)));
                fixtures.Add(("DPending", seed, InformationDiagnosticsExperiment.Create(sim, seed, true)));
            }
        }
        foreach (var (name, worldSeed, root) in fixtures)
        {
            var warm = new MctsRequest(root, new(64), eval, 123, CaptureBest: true);
            search.Search(warm); search.SearchWithTranspositions(warm);
            foreach (var (kind, budget) in quick
                ? new[] { ("Iterations", 600), ("Milliseconds", 25) }
                : new[] { ("Iterations", 600), ("Iterations", 6000), ("Iterations", 30000),
                          ("Milliseconds", 25), ("Milliseconds", 100), ("Milliseconds", 500) })
            foreach (ulong seed in quick ? new ulong[] { 123 } : new ulong[] { 123, 124 })
            {
                var req = new MctsRequest(root, Limits(kind, budget), eval, seed, CaptureBest: true);
                foreach (bool graph in Order(seed))
                {
                    var (r, g) = RunSearch(search, req, graph);
                    Check(sim, req, r, g);
                    summary.WriteLine(FormattableString.Invariant($"{name},{worldSeed},{seed},{kind},{budget},{(graph ? "Graph" : "Tree")},{r.CompletedIterations},{r.IncompleteIterations},{r.Nodes},{r.Actions},{r.Wins},{r.Losses},{r.StopReason},{ActionKey(r.Recommendation)},{r.MeanFitness:R},{r.BestFitness:R},{r.BestPath.Length},{r.Elapsed.TotalMilliseconds:R},{g?.ExpandedNodes},{g?.AllocatedEdges},{g?.LinkedEdges},{g?.KeyLookups},{g?.KeyHits},{g?.TableEntries},{g?.UnindexedNodes},{g?.SharedNodes},{g?.MaxIncomingEdges},{g?.StoredKeyIntegers},{g?.TreeActions},{g?.RolloutActions},{g?.RolloutCalls},{g?.NodeVisits},{g?.EdgeVisits}"));
                    if (name == "TargetSwap" && graph && kind == "Iterations" && budget >= 600 &&
                        g!.KeyHits == 0) throw new InvalidOperationException("TargetSwap positive control failed");
                    summary.Flush();
                    System.Console.WriteLine(FormattableString.Invariant($"MCTS graph: {name} world={worldSeed}, seed={seed}, {kind}={budget}, {(graph ? "Graph" : "Tree")}, completed={r.CompletedIterations}, actions={r.Actions}, hits={g?.KeyHits}, best={r.BestFitness:R}"));
                }
            }
        }
        System.Console.WriteLine($"CSV: mcts-transpositions-quality{suffix}.csv, mcts-transpositions-search{suffix}.csv");
    }

    internal static CombatState Small(CombatSimulator sim)
    {
        var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1);
        root.CreateCreature(EntityType.Enemy, 0, 12);
        sim.StartCombat(root);
        root.CreateCard((int)CardId.Strike, PileType.Hand);
        root.CreateCard((int)CardId.Strike, PileType.Hand);
        root.CreateCard((int)CardId.Defend, PileType.Hand);
        return root;
    }

    private static IEnumerable<bool> Order(ulong seed)
        => seed % 2 == 0 ? new[] { false, true } : new[] { true, false };

    private static (MctsResult Result, MctsGraphStatistics? Graph) RunSearch(MonteCarloTreeSearch search, MctsRequest req, bool graph)
    {
        if (!graph) return (search.Search(req), null);
        var r = search.SearchWithTranspositions(req);
        return (r.Result, r.Graph);
    }

    internal static void Check(CombatSimulator sim, MctsRequest req, MctsResult r, MctsGraphStatistics? g)
    {
        if (r.Actions > req.Limits.MaxActions || r.CompletedIterations > req.Limits.Iterations ||
            r.IncompleteIterations > 1 || r.Wins + r.Losses != r.CompletedIterations ||
            r.RootActions.Sum(x => x.Visits) != r.CompletedIterations ||
            (r.Recommendation is CombatAction a && !sim.IsLegal(req.Root, a)) ||
            r.RootActions.Any(x => (x.Visits == 0) != !x.MeanFitness.HasValue))
            throw new InvalidOperationException("MCTS result accounting mismatch");
        if (g != null && (g.StateNodes != r.Nodes || g.LinkedEdges != g.StateNodes - 1 + g.KeyHits ||
            g.KeyLookups != g.LinkedEdges || g.TableEntries + g.UnindexedNodes != g.StateNodes - 1 ||
            g.NodeVisits != g.EdgeVisits + r.CompletedIterations || g.EdgeVisits > g.TreeActions ||
            g.TreeActions + g.RolloutActions != r.Actions || g.SharedNodes > g.KeyHits ||
            g.TableEntries > 100_000))
            throw new InvalidOperationException("MCTS graph accounting mismatch");
        if (!req.CaptureBest) return;
        if (!r.BestFitness.HasValue)
        {
            if (r.BestPath.Length != 0 || r.CompletedIterations != 0)
                throw new InvalidOperationException("Missing incumbent witness");
            return;
        }
        if (r.BestPath.Length > req.Limits.MaxTrajectoryActions) throw new InvalidOperationException("Witness too deep");
        var copy = req.Root.Clone();
        foreach (var action in r.BestPath)
        {
            if (!sim.IsLegal(copy, action)) throw new InvalidOperationException("Illegal witness action");
            sim.ApplyAction(copy, action);
        }
        if (copy.Outcome == CombatOutcome.Ongoing ||
            req.Evaluator.Evaluate(copy, req.Root.Creature(req.Root.PlayerId).MaxHp) != r.BestFitness.Value)
            throw new InvalidOperationException("Incumbent replay disagreement");
    }

    // Full actual (perfect-information) combat policy comparison. Robust
    // child/visits, fresh search every decision, no incumbent-path execution.
    public static void RunPolicy(string[] args)
    {
        bool quick = args.Contains("--quick");
        string path = quick ? "mcts-transpositions-policy-quick.csv" : "mcts-transpositions-policy.csv";
        using var writer = new StreamWriter(path);
        writer.WriteLine("Scenario,WorldSeed,SearchSeed,BudgetKind,Budget,Mode,Outcome,Fitness,Hp,ActualActions,Turns,Searches,SearchActions,CompletedIterations,IncompleteIterations,BudgetStops,MissingRecommendation,SearchMs,ElapsedMs,KeyHits,KeyLookups,StateNodes");
        var sim = new CombatSimulator(StarterData.Create());
        var search = new MonteCarloTreeSearch(sim);
        var eval = new HpEvaluator();
        foreach (ulong worldSeed in Enumerable.Range(50, quick ? 1 : 4).Select(i => (ulong)i))
        {
            var root = InformationDiagnosticsExperiment.Create(sim, worldSeed, false);
            var warm = new MctsRequest(root, new(32), eval);
            search.Search(warm); search.SearchWithTranspositions(warm);
            foreach (ulong seed in quick ? new ulong[] { 123 } : new ulong[] { 123, 124 })
            foreach (var (kind, budget) in quick
                ? new[] { ("Iterations", 600), ("Milliseconds", 25) }
                : new[] { ("Iterations", 600), ("Iterations", 6000), ("Milliseconds", 25), ("Milliseconds", 100) })
            foreach (bool graph in Order(seed))
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var state = root.Clone();
                int maxHp = root.Creature(root.PlayerId).MaxHp;
                var rng = new Pcg32(seed, 17);
                long searches = 0, searchActions = 0, completed = 0, incomplete = 0, stops = 0;
                long hits = 0, lookups = 0, graphNodes = 0;
                int actual = 0;
                TimeSpan searchTime = TimeSpan.Zero;
                bool missing = false;
                while (state.Outcome == CombatOutcome.Ongoing && actual < 512)
                {
                    ulong decisionSeed = ((ulong)rng.NextUInt() << 32) | rng.NextUInt();
                    var req = new MctsRequest(state, Limits(kind, budget), eval, decisionSeed);
                    var (r, g) = RunSearch(search, req, graph);
                    Check(sim, req, r, g);
                    searches++; searchActions += r.Actions;
                    completed += r.CompletedIterations; incomplete += r.IncompleteIterations;
                    if (r.StopReason != MctsStopReason.IterationLimit) stops++;
                    searchTime += r.Elapsed;
                    if (g != null) { hits += g.KeyHits; lookups += g.KeyLookups; graphNodes += g.StateNodes; }
                    if (r.Recommendation is not CombatAction a) { missing = true; break; }
                    sim.ApplyAction(state, a);
                    actual++;
                }
                var outcome = state.Outcome switch
                {
                    CombatOutcome.Victory => PolicyOutcome.Victory,
                    CombatOutcome.Defeat => PolicyOutcome.Defeat,
                    _ => missing ? PolicyOutcome.MissingRecommendation : PolicyOutcome.ActionLimit
                };
                double? fitness = state.Outcome == CombatOutcome.Ongoing ? null : eval.Evaluate(state, maxHp);
                writer.WriteLine(FormattableString.Invariant($"D,{worldSeed},{seed},{kind},{budget},{(graph ? "Graph" : "Tree")},{outcome},{fitness:R},{state.Creature(state.PlayerId).Hp},{actual},{state.Turn - root.Turn},{searches},{searchActions},{completed},{incomplete},{stops},{missing},{searchTime.TotalMilliseconds:R},{clock.Elapsed.TotalMilliseconds:R},{(graph ? hits : (long?)null)},{(graph ? lookups : (long?)null)},{(graph ? graphNodes : (long?)null)}"));
                writer.Flush();
                System.Console.WriteLine(FormattableString.Invariant($"Graph policy: D seed={worldSeed}/{seed}, {kind}={budget}, {(graph ? "Graph" : "Tree")}, {outcome}, fitness={fitness:R}, searches={searches}"));
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }
}
