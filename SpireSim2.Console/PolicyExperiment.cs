using System.Globalization;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class PolicyExperiment
{
    public static void Run(string[] args)
    {
        int samples = args.Contains("--quick") ? 1 : 32;
        string path = args.Contains("--quick") ? "policy-results-quick.csv" : "policy-results.csv";
        using var writer = new StreamWriter(path);
        writer.WriteLine("Scenario,Enemies,EnemyHp,WorldSeed,SearchSeed,Iterations,Outcome,Fitness,Hp,Actions,Turns,Searches,SearchActions,CompletedIterations,IncompleteSearches,BudgetStops,SearchMs,ElapsedMs");
        var sim = new CombatSimulator(StarterData.Create());
        var runner = new CombatPolicyEvaluation(sim);
        foreach (var (name, enemies, hp) in new[] { ("A",1,40), ("B",2,40), ("C",3,30), ("D",3,40) })
        {
            var root = new CombatState(42);
            root.CreateCreature(EntityType.Player, 0, 80);
            for (int i = 0; i < enemies; i++) root.CreateCreature(EntityType.Enemy, 0, hp);
            CardId[] deck = [CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike, CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash, CardId.ShrugItOff, CardId.BurningPact, CardId.SwordBoomerang, CardId.FeelNoPain];
            foreach (var id in deck) root.CreateCard((int)id, PileType.Draw);
            root.ShuffleDrawPile(); sim.StartCombat(root);
            foreach (int budget in new[] { 0, 100, 600, 3000, 10000 })
            {
                var results = new List<PolicyCombatResult>();
                for (ulong seed = 0; seed < (ulong)samples; seed++)
                {
                    var r = runner.Run(root, budget, seed);
                    results.Add(r);
                    writer.WriteLine(FormattableString.Invariant($"{name},{enemies},{hp},42,{seed},{budget},{r.Outcome},{r.Fitness:R},{r.Hp},{r.Actions},{r.Turns},{r.Searches},{r.SearchActions},{r.CompletedIterations},{r.IncompleteSearches},{r.BudgetStops},{r.SearchTime.TotalMilliseconds:R},{r.Elapsed.TotalMilliseconds:R}"));
                    writer.Flush();
                }
                int wins = results.Count(r => r.Outcome == PolicyOutcome.Victory);
                int losses = results.Count(r => r.Outcome == PolicyOutcome.Defeat);
                double? mean = results.Average(r => r.Fitness);
                System.Console.WriteLine(FormattableString.Invariant($"Policy: scenario={name}, budget={budget}, samples={samples}, wins={wins}, losses={losses}, incomplete={samples-wins-losses}, meanFitness={mean:R}, meanHp={results.Average(r => r.Hp):F3}, meanActions={results.Average(r => r.Actions):F3}, meanTurns={results.Average(r => r.Turns):F3}, meanSearchMs={results.Average(r => r.SearchTime.TotalMilliseconds):F3}, meanElapsedMs={results.Average(r => r.Elapsed.TotalMilliseconds):F3}, budgetStops={results.Sum(r => r.BudgetStops)}"));
            }
        }
        System.Console.WriteLine($"CSV: {Path.GetFullPath(path)}");
    }
}
