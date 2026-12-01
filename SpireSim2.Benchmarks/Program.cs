using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using SpireSim2.Core;
BenchmarkSwitcher.FromAssembly(typeof(CloneBenchmarks).Assembly).Run(args);
[MemoryDiagnoser] public class CloneBenchmarks {
 [Params(20,40,80)] public int Cards {get;set;}
 private CombatState source=null!, target=null!;
 [GlobalSetup] public void Setup() { source=new(42); int p=source.CreateCreature(EntityType.Player,0,80); for(int i=0;i<3;i++)source.CreateCreature(EntityType.Enemy,i,50); for(int i=0;i<Cards;i++) { int c=source.CreateCard(i,PileType.Draw); if(i%4==0)source.Attributes(c).GetOrAdd(AttributeType.AttackDamage)=6; } for(int i=0;i<9;i++)source.CreateOwned(EntityType.Buff,i,p,2); target=source.Clone(); }
 [Benchmark(Baseline=true)] public CombatState Clone()=>source.Clone();
 [Benchmark] public CombatState CopyFrom(){target.CopyFrom(source);return target;}
}
[MemoryDiagnoser] public class SimulationBenchmarks {
 private CombatState source=null!, target=null!; private CombatSimulator sim=null!; private CombatAction action;
 [GlobalSetup] public void Setup() { sim=new(SpireSim2.GameData.StarterData.Create()); source=new(42); source.CreateCreature(EntityType.Player,0,80); int e=source.CreateCreature(EntityType.Enemy,0,50); sim.StartCombat(source); int c=source.CreateCard((int)CardId.Strike,PileType.Hand); action=new(ActionType.PlayCard,c,e); target=source.Clone(); Run(); }
 [Benchmark] public CombatState Run(){target.CopyFrom(source);sim.ApplyAction(target,action);return target;}
}
[MemoryDiagnoser] public class DecisionBenchmarks {
 private CombatState source=null!, pending=null!, target=null!; private CombatSimulator sim=null!; private CombatAction play, select;
 [GlobalSetup] public void Setup() { sim=new(SpireSim2.GameData.StarterData.Create()); source=new(42); source.CreateCreature(EntityType.Player,0,80); source.CreateCreature(EntityType.Enemy,0,50); sim.StartCombat(source); int h=source.CreateCard((int)CardId.Hologram,PileType.Hand); int a=source.CreateCard((int)CardId.Strike,PileType.Discard); source.CreateCard((int)CardId.Defend,PileType.Discard); play=new(ActionType.PlayCard,h); select=new(ActionType.SelectCard,a); pending=source.Clone(); sim.ApplyAction(pending,play); target=pending.Clone(); FullSelection(); ResumeSelection(); }
 [Benchmark] public CombatState FullSelection(){target.CopyFrom(source);sim.ApplyAction(target,play);sim.ApplyAction(target,select);return target;}
 [Benchmark] public CombatState ResumeSelection(){target.CopyFrom(pending);sim.ApplyAction(target,select);return target;}
 [Benchmark] public int LegalSelections(){Span<CombatAction> actions=stackalloc CombatAction[8];return sim.GetLegalActions(pending,actions);}
}
[MemoryDiagnoser] public class EventBenchmarks {
 private CombatState source=null!,target=null!; private CombatSimulator sim=null!; private CombatAction action;
 [GlobalSetup] public void Setup(){sim=new(SpireSim2.GameData.StarterData.Create());source=new();int p=source.CreateCreature(EntityType.Player,0,80),e=source.CreateCreature(EntityType.Enemy,0,50);sim.StartCombat(source);sim.CreateOwned(source,EntityType.Relic,(int)SpireSim2.GameData.RelicId.PenNib,p,9);sim.CreateOwned(source,EntityType.Buff,(int)SpireSim2.GameData.BuffId.Thorns,e,2);int c=source.CreateCard((int)CardId.Strike,PileType.Hand);action=new(ActionType.PlayCard,c,e);target=source.Clone();Run();}
 [Benchmark] public CombatState Run(){target.CopyFrom(source);sim.ApplyAction(target,action);return target;}
}
[MemoryDiagnoser] public class GeneralEffectBenchmarks {
 private CombatState source=null!,target=null!; private CombatSimulator sim=null!; private CombatAction action;
 [GlobalSetup] public void Setup(){sim=new(SpireSim2.GameData.StarterData.Create());source=new(42);source.CreateCreature(EntityType.Player,0,80);for(int i=0;i<3;i++)source.CreateCreature(EntityType.Enemy,0,100);sim.StartCombat(source);source.Player.Stars=3;int c=source.CreateCard((int)CardId.AstralPulse,PileType.Hand);action=new(ActionType.PlayCard,c);target=source.Clone();AreaMultiHit();}
 [Benchmark] public CombatState AreaMultiHit(){target.CopyFrom(source);sim.ApplyAction(target,action);return target;}
}
[MemoryDiagnoser] public class PowerBenchmarks {
 private CombatState source=null!,target=null!,complex=null!,complexTarget=null!; private CombatSimulator sim=null!; private CombatAction play,select; private int p,card;
 [GlobalSetup] public void Setup(){sim=new(SpireSim2.GameData.StarterData.Create());source=new(42);p=source.CreateCreature(EntityType.Player,0,80);source.CreateCreature(EntityType.Enemy,0,100);sim.StartCombat(source);sim.ApplyBuff(source,p,(int)SpireSim2.GameData.BuffId.FeelNoPain,3);sim.ApplyBuff(source,p,(int)SpireSim2.GameData.BuffId.DarkEmbrace,1);sim.ApplyBuff(source,p,(int)SpireSim2.GameData.BuffId.Juggernaut,6);card=source.CreateCard((int)CardId.Defend,PileType.Hand);source.Attributes(card).GetOrAdd(AttributeType.BlockValue)=8;int b=source.CreateCard((int)CardId.BurningPact,PileType.Hand);for(int i=0;i<8;i++)source.CreateCard((int)CardId.Strike,PileType.Draw);play=new(ActionType.PlayCard,b);select=new(ActionType.SelectCard,card);target=source.Clone();complex=source.Clone();for(int i=0;i<40;i++){int c=complex.CreateCard((int)CardId.Strike,PileType.Draw);complex.Attributes(c).GetOrAdd(AttributeType.BonusDamage)=i;}complexTarget=complex.Clone();ApplyBuffNew();ApplyBuffStack();NestedEventChain();CopyModifiedCard();}
 [Benchmark] public int ApplyBuffNew(){target.CopyFrom(source);return sim.ApplyBuff(target,p,(int)SpireSim2.GameData.BuffId.DemonForm,3);}
 [Benchmark] public int ApplyBuffStack(){target.CopyFrom(source);return sim.ApplyBuff(target,p,(int)SpireSim2.GameData.BuffId.FeelNoPain,3);}
 [Benchmark] public CombatState NestedEventChain(){target.CopyFrom(source);sim.ApplyAction(target,play);sim.ApplyAction(target,select);return target;}
 [Benchmark] public int CopyModifiedCard(){target.CopyFrom(source);return sim.CopyCard(target,card,PileType.Discard);}
 [Benchmark] public CombatState ComplexStateClone()=>complex.Clone();
 [Benchmark] public CombatState ComplexStateCopyFrom(){complexTarget.CopyFrom(complex);return complexTarget;}
}
[MemoryDiagnoser] public class ReplayBenchmarks {
 private CombatSimulator sim=null!; private CombatState cascade=null!,replay=null!,target=null!; private CombatAction cascadeAction,replayAction;
 [GlobalSetup] public void Setup(){sim=new(SpireSim2.GameData.StarterData.Create());cascade=new(42);cascade.CreateCreature(EntityType.Player,0,80);int e=cascade.CreateCreature(EntityType.Enemy,0,200);sim.StartCombat(cascade);replay=cascade.Clone();int r=replay.CreateCard((int)CardId.Rampage,PileType.Hand);replay.Attributes(r).GetOrAdd(AttributeType.Replay)=2;replayAction=new(ActionType.PlayCard,r,e);cascade.Player.Energy=5;for(int i=0;i<2;i++)cascade.CreateCard((int)CardId.Strike,PileType.Draw);for(int i=0;i<3;i++)cascade.CreateCard((int)CardId.Strike,PileType.Discard);int c=cascade.CreateCard((int)CardId.Cascade,PileType.Hand);cascadeAction=new(ActionType.PlayCard,c);target=cascade.Clone();AutoPlayReshuffle();ReplayAttack();}
 [Benchmark] public CombatState AutoPlayReshuffle(){target.CopyFrom(cascade);sim.ApplyAction(target,cascadeAction);return target;}
 [Benchmark] public CombatState ReplayAttack(){target.CopyFrom(replay);sim.ApplyAction(target,replayAction);return target;}
}
