using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class PimcExperiment
{
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        string path = quick ? "pimc-results-quick.csv" : "pimc-results.csv";
        using var writer = new StreamWriter(path);
        writer.WriteLine("Scenario,WorldSeed,SearchSeed,Mode,Worlds,IterationsPerWorld,Outcome,Fitness,Hp,Actions,Turns,Searches,PendingSearches,WorldsSearched,CompleteWorlds,CompletedIterations,SearchActions,MissingCoverage,SearchMs,ElapsedMs");
        var sim = new CombatSimulator(StarterData.Create()); var runner = new PimcPolicyEvaluation(sim);
        var configs = new List<(EvaluationMode Mode,int Worlds,int Iterations)> {
            (EvaluationMode.Random,1,0), (EvaluationMode.PerfectVisits,1,6000), (EvaluationMode.PerfectIncumbent,1,6000) };
        foreach (var mode in new[] { EvaluationMode.Visits, EvaluationMode.WorldMean })
            foreach (var (worlds,iterations) in new[] {(1,6000),(10,600),(60,100)}) configs.Add((mode,worlds,iterations));
        foreach (var (name,enemies,hp) in new[] {("A",1,40),("B",2,40),("C",3,30),("D",3,40)})
        foreach (int world in Enumerable.Range(42,quick ? 1 : 8))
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
                writer.WriteLine(FormattableString.Invariant($"{name},{world},{seed},{mode},{worlds},{iterations},{r.Outcome},{r.Fitness:R},{r.Hp},{r.Actions},{r.Turns},{r.Searches},{r.PendingSearches},{r.WorldsSearched},{r.CompleteWorlds},{r.CompletedIterations},{r.SearchActions},{r.MissingCoverage},{r.SearchTime.TotalMilliseconds:R},{r.Elapsed.TotalMilliseconds:R}"));
                writer.Flush();
                System.Console.WriteLine($"PIMC {name} world={world} seed={seed} {mode} {worlds}x{iterations}: {r.Outcome}, HP={r.Hp}");
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }
}
