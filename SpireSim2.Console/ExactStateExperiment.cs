using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class ExactStateExperiment
{
    // Fixed-world measurements only. No observation keys, hidden-information
    // policy, normalized identity or pruning. Identical limit/seed A/B checks.
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        string suffix = quick ? "-quick" : "";
        string summaryPath = $"exact-state-diagnostics{suffix}.csv";
        string depthPath = $"exact-state-depths{suffix}.csv";
        using var summary = new StreamWriter(summaryPath);
        using var depths = new StreamWriter(depthPath);
        summary.WriteLine("Scenario,WorldSeed,SearchSeed,Algorithm,Budget,MaxActions,Status,Fitness,RecommendationType,RecommendationCardId,RecommendationTargetId,TreeNodes,Actions,TerminalNodes,DepthCutoffs,CompletedIterations,IncompleteIterations,ObservedNodes,UniqueStates,DuplicateStates,SameDepthDuplicates,CrossDepthNewPairs,OngoingSameDepthDuplicates,TerminalDuplicates,UniqueStateDepthPairs,KeyIntegersStored,Truncated,PlainMs,InstrumentedMs,TrackingMs");
        depths.WriteLine("Scenario,WorldSeed,SearchSeed,Algorithm,Budget,Depth,Nodes,UniqueFirstSeen,SameDepthDuplicates,CrossDepthNewPairs,OngoingSameDepthDuplicates,TerminalNodes,TerminalDuplicates");

        var sim = new CombatSimulator(StarterData.Create());
        var dfs = new DepthFirstSearch(sim);
        var mcts = new MonteCarloTreeSearch(sim);
        var evaluator = new HpEvaluator();
        const ulong searchSeed = 123;
        const int cap = 100_000;
        var fixtures = new List<(string Name, ulong Seed, CombatState Root)>
        {
            ("TargetSwap", 42, TargetSwap(sim))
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
            // Small warmup for both methods. Measured budgets still identical.
            var warmDfs = new SearchRequest(root, new(2, 128), evaluator);
            dfs.Search(warmDfs); dfs.SearchWithExactStateDiagnostics(warmDfs, cap);
            var warmMcts = new MctsRequest(root, new(32), evaluator, searchSeed, CaptureBest: true);
            mcts.Search(warmMcts); mcts.SearchWithExactStateDiagnostics(warmMcts, cap);
            foreach (int budget in quick ? new[] { 4 } : new[] { 4, 8 })
            {
                const long maxActions = 50_000;
                var req = new SearchRequest(root, new(budget, maxActions), evaluator);
                var plain = dfs.Search(req);
                var instrumented = dfs.SearchWithExactStateDiagnostics(req, cap);
                var r = instrumented.Result;
                var d = instrumented.Diagnostics;
                if (r.Status != plain.Status || r.Fitness != plain.Fitness || !r.Path.SequenceEqual(plain.Path) ||
                    r.Nodes != plain.Nodes || r.Actions != plain.Actions || r.TerminalNodes != plain.TerminalNodes ||
                    r.DepthCutoffs != plain.DepthCutoffs || r.BudgetStopped != plain.BudgetStopped)
                    throw new InvalidOperationException("Exact-state tracking changed DFS work or result");
                CheckAccounting(d);
                if (!d.Truncated && d.ObservedNodes != r.Nodes)
                    throw new InvalidOperationException("DFS observation count mismatch");
                if (name == "TargetSwap" && budget == 4 && d.OngoingSameDepthDuplicates == 0)
                    throw new InvalidOperationException("Positive control has no expected transpositions");
                CombatAction? first = r.Path.Length == 0 ? null : r.Path[0];
                Write(name, worldSeed, "DFS", budget, maxActions, r.Status.ToString(), r.Fitness, first,
                    r.Nodes, r.Actions, r.TerminalNodes, r.DepthCutoffs, null, null, plain.Elapsed, r.Elapsed, d);
            }
            foreach (int budget in quick ? new[] { 600 } : new[] { 600, 6000, 30000 })
            {
                long maxActions = 512L * budget;
                var req = new MctsRequest(root, new(budget, MaxActions: maxActions), evaluator, searchSeed, CaptureBest: true);
                var plain = mcts.Search(req);
                var instrumented = mcts.SearchWithExactStateDiagnostics(req, cap);
                var r = instrumented.Result;
                var d = instrumented.Diagnostics;
                if (r.Recommendation != plain.Recommendation || r.MeanFitness != plain.MeanFitness ||
                    !r.RootActions.SequenceEqual(plain.RootActions) || !r.BestPath.SequenceEqual(plain.BestPath) ||
                    r.BestFitness != plain.BestFitness || r.CompletedIterations != plain.CompletedIterations ||
                    r.IncompleteIterations != plain.IncompleteIterations || r.Nodes != plain.Nodes ||
                    r.Actions != plain.Actions || r.Wins != plain.Wins || r.Losses != plain.Losses ||
                    r.StopReason != plain.StopReason)
                    throw new InvalidOperationException("Exact-state tracking changed MCTS work or result");
                CheckAccounting(d);
                if (d.ObservedNodes > r.Nodes || d.ObservedNodes > r.Actions + 1)
                    throw new InvalidOperationException("MCTS observation count mismatch");
                // MCTS allocated nodes include unreached children; terminal count
                // shown in depths counts reached tree terminals, not rollout wins.
                Write(name, worldSeed, "MCTS", budget, maxActions, r.StopReason.ToString(), r.MeanFitness,
                    r.Recommendation, r.Nodes, r.Actions, d.Depths.Sum(x => x.TerminalNodes), null,
                    r.CompletedIterations, r.IncompleteIterations, plain.Elapsed, r.Elapsed, d);
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(summaryPath)}, {Path.GetFullPath(depthPath)}");

        void Write(string name, ulong seed, string algorithm, int budget, long maxActions,
            string status, double? fitness, CombatAction? recommendation, long nodes, long actions,
            long terminalNodes, long? cutoffs, int? completed, int? incomplete, TimeSpan plain,
            TimeSpan instrumented, ExactStateDiagnostics d)
        {
            // DFS has no search random stream; leave SearchSeed empty.
            ulong? rngSeed = algorithm == "MCTS" ? searchSeed : null;
            string prefix = FormattableString.Invariant($"{name},{seed},{rngSeed},{algorithm},{budget}");
            summary.WriteLine(prefix + "," + FormattableString.Invariant($"{maxActions},{status},{fitness:R},{recommendation?.Type},{recommendation?.CardId},{recommendation?.TargetId},{nodes},{actions},{terminalNodes},{cutoffs},{completed},{incomplete},{d.ObservedNodes},{d.UniqueStates},{d.DuplicateStates},{d.SameDepthDuplicates},{d.CrossDepthNewPairs},{d.OngoingSameDepthDuplicates},{d.TerminalDuplicates},{d.UniqueStateDepthPairs},{d.StoredKeyIntegers},{d.Truncated},{plain.TotalMilliseconds:R},{instrumented.TotalMilliseconds:R},{d.TrackingTime.TotalMilliseconds:R}"));
            foreach (var x in d.Depths)
                depths.WriteLine(prefix + "," + FormattableString.Invariant($"{x.Depth},{x.Nodes},{x.UniqueFirstSeen},{x.SameDepthDuplicates},{x.CrossDepthNewPairs},{x.OngoingSameDepthDuplicates},{x.TerminalNodes},{x.TerminalDuplicates}"));
            summary.Flush(); depths.Flush();
            System.Console.WriteLine($"Exact states: {name} world={seed}, {algorithm} budget={budget}, reached={d.ObservedNodes}, unique={d.UniqueStates}, sameDepth={d.SameDepthDuplicates}, crossDepth={d.CrossDepthNewPairs}, ongoingSameDepth={d.OngoingSameDepthDuplicates}, truncated={d.Truncated}, identical search result");
        }
    }

    internal static CombatState TargetSwap(CombatSimulator sim)
    {
        var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 12);
        root.CreateCreature(EntityType.Enemy, 0, 24);
        root.CreateCreature(EntityType.Enemy, 0, 24);
        sim.StartCombat(root);
        root.CreateCard((int)CardId.Strike, PileType.Hand);
        root.CreateCard((int)CardId.Strike, PileType.Hand);
        root.CreateCard((int)CardId.Defend, PileType.Hand);
        return root;
    }

    private static void CheckAccounting(ExactStateDiagnostics d)
    {
        if (d.ObservedNodes != d.Depths.Sum(x => x.Nodes) ||
            d.UniqueStates != d.Depths.Sum(x => x.UniqueFirstSeen) ||
            d.SameDepthDuplicates != d.Depths.Sum(x => x.SameDepthDuplicates) ||
            d.CrossDepthNewPairs != d.Depths.Sum(x => x.CrossDepthNewPairs) ||
            d.OngoingSameDepthDuplicates != d.Depths.Sum(x => x.OngoingSameDepthDuplicates) ||
            d.TerminalDuplicates != d.Depths.Sum(x => x.TerminalDuplicates) ||
            d.DuplicateStates != d.SameDepthDuplicates + d.CrossDepthNewPairs ||
            d.UniqueStateDepthPairs != d.UniqueStates + d.CrossDepthNewPairs ||
            d.Depths.Any(x => x.Nodes != x.UniqueFirstSeen + x.SameDepthDuplicates + x.CrossDepthNewPairs ||
                x.OngoingSameDepthDuplicates > x.SameDepthDuplicates || x.TerminalDuplicates > x.TerminalNodes))
            throw new InvalidOperationException("Exact-state diagnostic accounting mismatch");
    }
}
