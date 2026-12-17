using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class InformationKeyComparisonExperiment
{
    // Same exact roots and seeds as 6.2c.3. Stage timing is diagnostic, BDN
    // measures uninstrumented calls; never use the projected run for timings.
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        string path = quick ? "information-key-comparison-quick.csv" : "information-key-comparison.csv";
        using var writer = new StreamWriter(path);
        writer.WriteLine("Context,WorldSeed,SearchSeed,Budget,Completed,Incomplete,StopReason,Wins,Losses,RecommendationType,RecommendationCardId,RecommendationTargetId,MeanFitness,Nodes,SearchActions,TreeActions,RolloutActions,KeyCalls,KeyHits,KeyMisses,KeyCharacters,KeyIntegers,ReferenceMs,CompactMs,ReferenceKeyMs,CompactKeyMs,ReferenceLookupMs,CompactLookupMs,ReferenceExpansionMs,CompactExpansionMs");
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
            var warm = new InformationSearchRequest(observation, new(64), eval, searchSeed)
            { SamplingMode = WorldSamplingMode.FreshClone };
            search.SearchWithDiagnostics(warm with { KeyMode = InformationKeyMode.ReferenceString });
            search.SearchWithDiagnostics(warm);
            foreach (int budget in quick ? new[] { 600 } : new[] { 600, 6000, 30000 })
            {
                var request = new InformationSearchRequest(observation, new(budget, MaxActions: 512L * budget), eval, searchSeed)
                { SamplingMode = WorldSamplingMode.FreshClone };
                var reference = search.SearchWithDiagnostics(request with { KeyMode = InformationKeyMode.ReferenceString });
                var compact = search.SearchWithDiagnostics(request);
                InformationDiagnosticsExperiment.CheckTreeAgreement(reference, compact);
                var r = compact.Result;
                writer.WriteLine(FormattableString.Invariant($"{context},{world},{searchSeed},{budget},{r.CompletedIterations},{r.IncompleteIterations},{r.StopReason},{r.Wins},{r.Losses},{r.Recommendation?.Type},{r.Recommendation?.CardId},{r.Recommendation?.TargetId},{r.MeanFitness:R},{r.Nodes},{r.Actions},{compact.TreeActions},{compact.RolloutActions},{compact.KeyCalls},{compact.KeyHits},{compact.KeyMisses},{reference.KeyCharacters},{compact.KeyIntegers},{reference.Result.Elapsed.TotalMilliseconds:R},{compact.Result.Elapsed.TotalMilliseconds:R},{reference.KeyTime.TotalMilliseconds:R},{compact.KeyTime.TotalMilliseconds:R},{reference.LookupTime.TotalMilliseconds:R},{compact.LookupTime.TotalMilliseconds:R},{reference.ExpansionTime.TotalMilliseconds:R},{compact.ExpansionTime.TotalMilliseconds:R}"));
                writer.Flush();
                System.Console.WriteLine($"Information key comparison: {context} world={world} budget={budget}, actions={r.Actions}, nodes={r.Nodes}, identical result and tree statistics");
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }

}
