using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class DiagnosticExperiment
{
    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        using var summary = new StreamWriter(quick ? "diagnostic-quick.csv" : "diagnostic.csv");
        using var detail = new StreamWriter(quick ? "diagnostic-actions-quick.csv" : "diagnostic-actions.csv");
        summary.WriteLine("Scenario,Budget,Seed,Mode,Outcome,Hp,Actions,Turns,RootBest,FinalFitness,Iterations,BudgetStops");
        detail.WriteLine("Scenario,Budget,Seed,Mode,Step,Turn,Hp,VisitsAction,BestAction,Executed,BestFitness,BestPath,Iterations,Stop");
        var sim = new CombatSimulator(StarterData.Create());
        var search = new MonteCarloTreeSearch(sim);
        var eval = new HpEvaluator();
        foreach (var (name,hp) in new[] { ("C",30), ("D",40) })
        {
            var root = new CombatState(42);
            root.CreateCreature(EntityType.Player,0,80);
            for(int i=0;i<3;i++) root.CreateCreature(EntityType.Enemy,0,hp);
            foreach(var id in new[] { CardId.Strike,CardId.Strike,CardId.Strike,CardId.Strike,CardId.Defend,CardId.Defend,CardId.Defend,CardId.Bash,CardId.ShrugItOff,CardId.BurningPact,CardId.SwordBoomerang,CardId.FeelNoPain }) root.CreateCard((int)id,PileType.Draw);
            root.ShuffleDrawPile(); sim.StartCombat(root);
            foreach(int budget in quick ? new[] {100,600} : new[] {100,600,3000,10000,30000,100000})
            foreach(ulong seed in Enumerable.Range(0,quick?1:8).Select(i=>(ulong)i))
            foreach(string mode in new[] {"Visits","RandomTies","Incumbent"})
            {
                var state = root.Clone(); var rng = new Pcg32(seed,17);
                var plan = new Queue<CombatAction>(); double? incumbent = null, rootBest = null;
                int step=0, stops=0; long iterations=0;
                while(state.Outcome==CombatOutcome.Ongoing && step<512)
                {
                    ulong decisionSeed=((ulong)rng.NextUInt()<<32)|rng.NextUInt();
                    var r=search.Search(new(state,new(budget,MaxActions:512L*budget),eval,decisionSeed,true,mode=="RandomTies"));
                    iterations+=r.CompletedIterations; if(r.StopReason!=MctsStopReason.IterationLimit) stops++;
                    if(step==0) rootBest=r.BestFitness;
                    if(r.BestFitness.HasValue)
                    {
                        var replay=state.Clone();
                        foreach(var a in r.BestPath) sim.ApplyAction(replay,a);
                        if(replay.Outcome==CombatOutcome.Ongoing || eval.Evaluate(replay,80)!=r.BestFitness.Value) throw new InvalidOperationException("Best path replay mismatch");
                        if(mode=="Incumbent" && (!incumbent.HasValue || r.BestFitness.Value>incumbent.Value)) { incumbent=r.BestFitness; plan=new Queue<CombatAction>(r.BestPath); }
                    }
                    CombatAction? chosen=mode=="Incumbent" && plan.Count>0 ? plan.Dequeue() : r.Recommendation;
                    if(!chosen.HasValue) break;
                    detail.WriteLine(FormattableString.Invariant($"{name},{budget},{seed},{mode},{step},{state.Turn},{state.Creature(state.PlayerId).Hp},{Key(r.Recommendation)},{Key(r.BestPath.Length>0?r.BestPath[0]:null)},{Key(chosen)},{r.BestFitness:R},{string.Join(";",r.BestPath.Select(a=>Key(a)))},{r.CompletedIterations},{r.StopReason}"));
                    sim.ApplyAction(state,chosen.Value); step++;
                }
                double? final=state.Outcome==CombatOutcome.Ongoing?null:eval.Evaluate(state,80);
                if(mode=="Incumbent" && incumbent.HasValue && final.HasValue && final.Value<incumbent.Value) throw new InvalidOperationException("Incumbent lost");
                summary.WriteLine(FormattableString.Invariant($"{name},{budget},{seed},{mode},{state.Outcome},{state.Creature(state.PlayerId).Hp},{step},{state.Turn-root.Turn},{rootBest:R},{final:R},{iterations},{stops}"));
                summary.Flush(); detail.Flush();
                System.Console.WriteLine($"Diagnostic {name} {budget} {seed} {mode}: {state.Outcome}, HP={state.Creature(state.PlayerId).Hp}");
            }
        }
    }
    private static string Key(CombatAction? a) => a is CombatAction v ? $"{v.Type}:{v.CardId}:{v.TargetId}" : "";
}
