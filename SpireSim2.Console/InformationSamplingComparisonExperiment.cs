using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class InformationSamplingComparisonExperiment
{
    // Match 6.2c.4 fixtures exactly, holding the compact key and policy constant.
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        string path = quick ? "information-sampling-comparison-quick.csv" : "information-sampling-comparison.csv";
        using var writer = new StreamWriter(path);
        writer.WriteLine("Context,WorldSeed,SearchSeed,Budget,Completed,Incomplete,StopReason,Wins,Losses,RecommendationType,RecommendationCardId,RecommendationTargetId,MeanFitness,Nodes,SearchActions,TreeActions,RolloutActions,Samples,KeyCalls,KeyHits,KeyMisses,KeyIntegers,FreshMs,ReuseMs,FreshSampleMs,ReuseSampleMs,FreshKeyMs,ReuseKeyMs,FreshExpansionMs,ReuseExpansionMs,FreshRolloutMs,ReuseRolloutMs");
        var sim = new CombatSimulator(StarterData.Create());
        var search = new InformationSetMonteCarloTreeSearch(sim);
        var eval = new HpEvaluator();
        const ulong searchSeed = 123;
        foreach (int world in Enumerable.Range(50, quick ? 1 : 2))
        foreach (bool pending in new[] { false, true })
        {
            string context = pending ? "Pending" : "Opening";
            var root = InformationDiagnosticsExperiment.Create(sim, (ulong)world, pending);
            var observation = new CombatObservation(sim, root);
            var warm = new InformationSearchRequest(observation, new(64), eval, searchSeed);
            search.SearchWithDiagnostics(warm with { SamplingMode = WorldSamplingMode.FreshClone });
            search.SearchWithDiagnostics(warm);
            foreach (int budget in quick ? new[] { 600 } : new[] { 600, 6000, 30000 })
            {
                var request = new InformationSearchRequest(observation, new(budget, MaxActions: 512L * budget), eval, searchSeed);
                var fresh = search.SearchWithDiagnostics(request with { SamplingMode = WorldSamplingMode.FreshClone });
                var reuse = search.SearchWithDiagnostics(request);
                InformationDiagnosticsExperiment.CheckTreeAgreement(fresh, reuse);
                if (fresh.KeyCharacters != reuse.KeyCharacters || fresh.KeyIntegers != reuse.KeyIntegers)
                    throw new InvalidOperationException("Sampling mode changed information key payload totals");
                var r = reuse.Result;
                writer.WriteLine(FormattableString.Invariant($"{context},{world},{searchSeed},{budget},{r.CompletedIterations},{r.IncompleteIterations},{r.StopReason},{r.Wins},{r.Losses},{r.Recommendation?.Type},{r.Recommendation?.CardId},{r.Recommendation?.TargetId},{r.MeanFitness:R},{r.Nodes},{r.Actions},{reuse.TreeActions},{reuse.RolloutActions},{reuse.Samples},{reuse.KeyCalls},{reuse.KeyHits},{reuse.KeyMisses},{reuse.KeyIntegers},{fresh.Result.Elapsed.TotalMilliseconds:R},{reuse.Result.Elapsed.TotalMilliseconds:R},{fresh.SampleTime.TotalMilliseconds:R},{reuse.SampleTime.TotalMilliseconds:R},{fresh.KeyTime.TotalMilliseconds:R},{reuse.KeyTime.TotalMilliseconds:R},{fresh.ExpansionTime.TotalMilliseconds:R},{reuse.ExpansionTime.TotalMilliseconds:R},{fresh.RolloutTime.TotalMilliseconds:R},{reuse.RolloutTime.TotalMilliseconds:R}"));
                writer.Flush();
                System.Console.WriteLine($"Information sampling comparison: {context} world={world} budget={budget}, actions={r.Actions}, nodes={r.Nodes}, identical result and tree statistics");
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }
}
