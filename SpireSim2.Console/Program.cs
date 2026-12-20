using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
if(args.Contains("--restricted-rollout-search")) { RestrictedRolloutExperiment.Run(args); return; }
if(args.Contains("--restricted-rollout-policy")) { RestrictedRolloutExperiment.RunPolicy(args); return; }
if(args.Contains("--rollout-weights")) { RolloutWeightExperiment.Run(args); return; }
if(args.Contains("--rollout-weight-policy")) { RolloutWeightExperiment.RunPolicy(args); return; }
if(args.Contains("--rollout-strategies")) { RolloutStrategyExperiment.Run(args); return; }
if(args.Contains("--rollout-strategy-policy")) { RolloutStrategyExperiment.RunPolicy(args); return; }
if(args.Contains("--mcts-transpositions")) { MctsTranspositionExperiment.Run(args); return; }
if(args.Contains("--mcts-transposition-policy")) { MctsTranspositionExperiment.RunPolicy(args); return; }
if(args.Contains("--dfs-transpositions")) { DfsTranspositionExperiment.Run(args); return; }
if(args.Contains("--exact-state-diagnostics")) { ExactStateExperiment.Run(args); return; }
if(args.Contains("--information-sampling-comparison")) { InformationSamplingComparisonExperiment.Run(args); return; }
if(args.Contains("--information-key-comparison")) { InformationKeyComparisonExperiment.Run(args); return; }
if(args.Contains("--information-diagnostics")) { InformationDiagnosticsExperiment.Run(args); return; }
if(args.Contains("--information")) { InformationExperiment.Run(args); return; }
if(args.Contains("--pimc")) { PimcExperiment.Run(args); return; }
if(args.Contains("--diagnostic")) { DiagnosticExperiment.Run(args); return; }
if(args.Contains("--policy")) { PolicyExperiment.Run(args); return; }
if(args.Contains("--mcts")) {
    var engine = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
    root.CreateCreature(EntityType.Player, 0, 1); root.CreateCreature(EntityType.Enemy, 0, 12);
    engine.StartCombat(root);
    root.CreateCard((int)CardId.Strike, PileType.Hand); root.CreateCard((int)CardId.Strike, PileType.Hand);
    root.CreateCard((int)CardId.Defend, PileType.Hand);
    var eval = new HpEvaluator(); var dfs = new DepthFirstSearch(engine);
    var legal = new CombatAction[32]; int count = engine.GetLegalActions(root, legal);
    var values = new Dictionary<CombatAction, double>();
    for (int i = 0; i < count; i++) {
        var child = root.Clone(); engine.ApplyAction(child, legal[i]);
        var exact = dfs.Search(new(child, new(16), eval));
        if (exact.Status != SearchStatus.Optimal) throw new InvalidOperationException("Reference not proven");
        values.Add(legal[i], exact.Fitness!.Value);
        System.Console.WriteLine($"Exact: {legal[i]}, fitness={exact.Fitness}");
    }
    double optimum = values.Values.Max(); var search = new MonteCarloTreeSearch(engine);
    foreach (int budget in new[] { 10, 100, 600, 3000 }) {
        int optimal = 0, missing = 0; double regret = 0;
        for (ulong seed = 0; seed < 16; seed++) {
            var r = search.Search(new(root, new(budget), eval, seed));
            if (r.Recommendation is not CombatAction a) { missing++; continue; }
            double loss = optimum - values[a]; regret += loss; if (loss == 0) optimal++;
        }
        System.Console.WriteLine($"Quality: budget={budget}, optimal={optimal}/16, missing={missing}, meanRegret={(missing == 16 ? double.NaN : regret / (16-missing))}");
    }
    return;
}
if(args.Contains("--search")) {
    var engine=new CombatSimulator(StarterData.Create()); var root=new CombatState(42);
    root.CreateCreature(EntityType.Player,0,1); int enemy=root.CreateCreature(EntityType.Enemy,0,6);
    engine.StartCombat(root); root.CreateCard((int)CardId.Strike,PileType.Hand);
    var result=new DepthFirstSearch(engine).Search(new(root,new(4),new HpEvaluator()));
    System.Console.WriteLine($"Perfect-information reference: {result.Status}, fitness={result.Fitness}, nodes={result.Nodes}, actions={result.Actions}");
    foreach(var action in result.Path) System.Console.WriteLine(action);
    return;
}
var sim=new CombatSimulator(StarterData.Create()); var s=StarterData.CreateScenario(); sim.StartCombat(s);
var actions=new CombatAction[128];
while(s.Outcome==CombatOutcome.Ongoing&&s.Turn<=30) {
    int n=sim.GetLegalActions(s,actions); if(n>actions.Length) { Array.Resize(ref actions,n); sim.GetLegalActions(s,actions); }
    if(n==0)throw new InvalidOperationException("No legal action in ongoing combat"); var a=actions[n>1?1:0]; System.Console.WriteLine($"Turn {s.Turn}: {a} | HP {s.Creature(s.PlayerId).Hp}, energy {s.Player.Energy}"); sim.ApplyAction(s,a);
}
System.Console.WriteLine($"Outcome: {s.Outcome}; HP: {s.Creature(s.PlayerId).Hp}");
