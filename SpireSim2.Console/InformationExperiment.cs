using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class InformationExperiment
{
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        bool all = args.Contains("--all");
        string path = $"information-results{(all ? "-all" : "-D")}{(quick ? "-quick" : "")}.csv";
        using var writer = new StreamWriter(path);
        writer.WriteLine("Scenario,WorldSeed,SearchSeed,Mode,Trees,IterationsPerTree,TotalBudget,Outcome,Fitness,Hp,Actions,Turns,Searches,PendingSearches,SampledWorlds,CompleteWorlds,CompletedIterations,SearchActions,MissingCoverage,BudgetStops,InformationNodes,SearchMs,ElapsedMs");
        var sim = new CombatSimulator(StarterData.Create()); var runner = new PimcPolicyEvaluation(sim);
        var configs = new List<(EvaluationMode Mode,int Worlds,int Iterations)> {
            (EvaluationMode.WorldMean,15,400), (EvaluationMode.WorldMean,60,100),
            (EvaluationMode.WorldMean,300,20), (EvaluationMode.Visits,8,750),
            (EvaluationMode.WorldMean,5,6000), (EvaluationMode.Visits,60,500) };
        foreach (int budget in new[] {6000,30000})
            foreach (var mode in new[] {EvaluationMode.InformationVisits, EvaluationMode.InformationMean,
                EvaluationMode.PerfectVisits, EvaluationMode.PerfectIncumbent})
                configs.Add((mode,1,budget));
        foreach (var (name,enemies,hp) in new[] {("A",1,40),("B",2,40),("C",3,30),("D",3,40)})
        {
        if (!all && name != "D") continue;
        foreach (int world in Enumerable.Range(50,quick ? 1 : 8))
        {
            var root = new CombatState((ulong)world);
            root.CreateCreature(EntityType.Player,0,80);
            for (int i=0;i<enemies;i++) root.CreateCreature(EntityType.Enemy,0,hp);
            foreach (var id in new[] {CardId.Strike,CardId.Strike,CardId.Strike,CardId.Strike,CardId.Defend,CardId.Defend,CardId.Defend,CardId.Bash,CardId.ShrugItOff,CardId.BurningPact,CardId.SwordBoomerang,CardId.FeelNoPain})
                root.CreateCard((int)id,PileType.Draw);
            root.ShuffleDrawPile(); sim.StartCombat(root);
            foreach (int seed in Enumerable.Range(0,quick ? 1 : 2))
            foreach (var (mode,worlds,iterations) in configs)
            {
                var r = runner.Run(root,mode,worlds,iterations,(ulong)seed);
                writer.WriteLine(FormattableString.Invariant($"{name},{world},{seed},{mode},{worlds},{iterations},{worlds*iterations},{r.Outcome},{r.Fitness:R},{r.Hp},{r.Actions},{r.Turns},{r.Searches},{r.PendingSearches},{r.WorldsSearched},{r.CompleteWorlds},{r.CompletedIterations},{r.SearchActions},{r.MissingCoverage},{r.BudgetStops},{r.InformationNodes},{r.SearchTime.TotalMilliseconds:R},{r.Elapsed.TotalMilliseconds:R}"));
                writer.Flush();
                System.Console.WriteLine($"Comparison {name} world={world} seed={seed} {mode} {worlds}x{iterations}: {r.Outcome}, HP={r.Hp}");
            }
        }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }
}
