using SpireSim2.Core;
using SpireSim2.GameData;
var sim=new CombatSimulator(StarterData.Create()); var s=StarterData.CreateScenario(); sim.StartCombat(s);
var actions=new CombatAction[128];
while(s.Outcome==CombatOutcome.Ongoing&&s.Turn<=30) {
    int n=sim.GetLegalActions(s,actions); if(n>actions.Length) { Array.Resize(ref actions,n); sim.GetLegalActions(s,actions); }
    if(n==0)throw new InvalidOperationException("No legal action in ongoing combat"); var a=actions[n>1?1:0]; System.Console.WriteLine($"Turn {s.Turn}: {a} | HP {s.Creature(s.PlayerId).Hp}, energy {s.Player.Energy}"); sim.ApplyAction(s,a);
}
System.Console.WriteLine($"Outcome: {s.Outcome}; HP: {s.Creature(s.PlayerId).Hp}");
