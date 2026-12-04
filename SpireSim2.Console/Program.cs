using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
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
