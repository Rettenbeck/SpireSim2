using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class DfsTranspositionExperiment
{
    // Fixed depth and action limits, no wall-clock cap. Complete bounded searches
    // must agree exactly; at equal action cap, skipped work can improve the
    // incumbent or finish the bound earlier, so result equality is not required.
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        string path = quick ? "dfs-transpositions-quick.csv" : "dfs-transpositions.csv";
        using var writer = new StreamWriter(path);
        writer.WriteLine("Scenario,WorldSeed,Depth,MaxActions,MaxEntries,PlainStatus,TableStatus,PlainFitness,TableFitness,PlainPathLength,TablePathLength,PathAgreement,PlainBudgetStopped,TableBudgetStopped,PlainNodes,TableNodes,PlainActions,TableActions,PlainTerminalNodes,TableTerminalNodes,PlainDepthCutoffs,TableDepthCutoffs,Lookups,Hits,Misses,Reservations,CompletedEntries,AbandonedEntries,CapacityMisses,PeakEntries,StoredKeyIntegers,PeakKeyIntegers,PlainMs,TableMs,PlainFirstAction,TableFirstAction");
        var sim = new CombatSimulator(StarterData.Create());
        var dfs = new DepthFirstSearch(sim);
        var eval = new HpEvaluator();
        const int cap = 100_000;
        var fixtures = new List<(string Name, ulong Seed, CombatState Root, int[] Depths)>
        {
            ("ProvenWin", 42, ProvenWin(sim), new[] { 4 }),
            ("TargetSwap", 42, ExactStateExperiment.TargetSwap(sim), quick ? new[] { 8 } : new[] { 4, 8 })
        };
        if (!quick)
        {
            foreach (ulong seed in new ulong[] { 50, 51 })
            {
                fixtures.Add(("DOpening", seed, InformationDiagnosticsExperiment.Create(sim, seed, false), new[] { 4, 6, 8 }));
                fixtures.Add(("DPending", seed, InformationDiagnosticsExperiment.Create(sim, seed, true), new[] { 4, 6, 8 }));
            }
        }

        foreach (var (name, seed, root, depths) in fixtures)
        {
            var warm = new SearchRequest(root, new(2, 128), eval);
            dfs.Search(warm); dfs.SearchWithTranspositions(warm, cap);
            foreach (int depth in depths)
            {
                // Preserve previous 50k workloads at depth 4/8; intermediate
                // depth 6 has a larger cap to seek complete bounded D results.
                long maxActions = depth == 6 ? 250_000 : 50_000;
                var req = new SearchRequest(root, new(depth, maxActions), eval);
                var plain = dfs.Search(req);
                var report = dfs.SearchWithTranspositions(req, cap);
                var cached = report.Result;
                var t = report.Table;

                Check(req, plain, report, cap);
                Replay(sim, req, plain); Replay(sim, req, cached);
                if (name == "ProvenWin" &&
                    (plain.Status != SearchStatus.Optimal || plain.Fitness != 1 || t.Hits == 0 || cached.Actions >= plain.Actions))
                    throw new InvalidOperationException("ProvenWin positive control failed");
                if (name == "TargetSwap" && depth == 8 &&
                    (plain.BudgetStopped || cached.BudgetStopped || t.Hits == 0 || cached.Actions >= plain.Actions))
                    throw new InvalidOperationException("TargetSwap positive control failed");

                bool samePath = plain.Path.SequenceEqual(cached.Path);
                writer.WriteLine(FormattableString.Invariant($"{name},{seed},{depth},{maxActions},{cap},{plain.Status},{cached.Status},{plain.Fitness:R},{cached.Fitness:R},{plain.Path.Length},{cached.Path.Length},{samePath},{plain.BudgetStopped},{cached.BudgetStopped},{plain.Nodes},{cached.Nodes},{plain.Actions},{cached.Actions},{plain.TerminalNodes},{cached.TerminalNodes},{plain.DepthCutoffs},{cached.DepthCutoffs},{t.Lookups},{t.Hits},{t.Misses},{t.Reservations},{t.CompletedEntries},{t.AbandonedEntries},{t.CapacityMisses},{t.PeakEntries},{t.StoredKeyIntegers},{t.PeakKeyIntegers},{plain.Elapsed.TotalMilliseconds:R},{cached.Elapsed.TotalMilliseconds:R},{First(plain)},{First(cached)}"));
                writer.Flush();
                System.Console.WriteLine(FormattableString.Invariant($"DFS table: {name} world={seed}, depth={depth}, plain={plain.Actions}, table={cached.Actions}, hits={t.Hits}/{t.Lookups}, completedEntries={t.CompletedEntries}, abandoned={t.AbandonedEntries}, status={plain.Status}/{cached.Status}, fitness={plain.Fitness:R}/{cached.Fitness:R}, samePath={samePath}"));
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }

    private static string First(SearchResult r)
        => r.Path.Length == 0 ? "" : $"{r.Path[0].Type}:{r.Path[0].CardId}:{r.Path[0].TargetId}";

    internal static CombatState ProvenWin(CombatSimulator sim)
    {
        var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1);
        for (int i = 0; i < 3; i++) root.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(root);
        for (int i = 0; i < 3; i++) root.CreateCard((int)CardId.Strike, PileType.Hand);
        return root;
    }

    private static void Check(SearchRequest req, SearchResult plain, DfsTranspositionReport report, int cap)
    {
        var r = report.Result;
        var t = report.Table;
        if (r.Nodes != r.Actions + 1 || r.Actions > req.Limits.MaxActions ||
            t.Lookups != t.Hits + t.Reservations + t.CapacityMisses ||
            t.Reservations != t.CompletedEntries + t.AbandonedEntries ||
            t.PeakEntries > cap || t.PeakEntries < t.CompletedEntries ||
            t.PeakKeyIntegers < t.StoredKeyIntegers ||
            t.Lookups > r.Nodes - r.TerminalNodes - r.DepthCutoffs ||
            (!r.BudgetStopped && t.AbandonedEntries != 0))
            throw new InvalidOperationException("Transposition table accounting mismatch");

        if (!plain.BudgetStopped)
        {
            if (r.BudgetStopped || r.Status != plain.Status || r.Fitness != plain.Fitness ||
                !r.Path.SequenceEqual(plain.Path) || r.Actions > plain.Actions ||
                (r.DepthCutoffs > 0) != (plain.DepthCutoffs > 0))
                throw new InvalidOperationException("Completed bounded DFS disagrees with table");
        }
        else if (plain.Fitness is double value && (!r.Fitness.HasValue || r.Fitness.Value < value))
            throw new InvalidOperationException("Table returned a worse incumbent under the same action limit");
    }

    private static void Replay(CombatSimulator sim, SearchRequest req, SearchResult result)
    {
        if (!result.Fitness.HasValue)
        {
            if (result.Path.Length != 0 || result.Status != SearchStatus.NoTerminalFound)
                throw new InvalidOperationException("Missing terminal witness");
            return;
        }
        if (result.Path.Length > req.Limits.MaxDepth) throw new InvalidOperationException("Witness exceeds depth bound");
        var s = req.Root.Clone();
        foreach (var action in result.Path)
        {
            if (!sim.IsLegal(s, action)) throw new InvalidOperationException("Illegal witness action");
            sim.ApplyAction(s, action);
        }
        if (s.Outcome == CombatOutcome.Ongoing ||
            req.Evaluator.Evaluate(s, req.Root.Creature(req.Root.PlayerId).MaxHp) != result.Fitness.Value)
            throw new InvalidOperationException("Witness replay disagreement");
    }
}
