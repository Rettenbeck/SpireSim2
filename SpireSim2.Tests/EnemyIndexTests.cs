using SpireSim2.Core;
using SpireSim2.GameData;
using Xunit;

public class EnemyIndexTests
{
    [Fact] public void OrderedIndexSurvivesDeletionGrowthAndCopy()
    {
        var s=new CombatState(); s.CreateCreature(EntityType.Player,0,80);
        var ids=new List<int>();
        for(int i=0;i<40;i++) { s.CreateCard((int)CardId.Strike); ids.Add(s.CreateCreature(EntityType.Enemy,0,100)); }
        var clone=s.Clone();
        foreach(int id in ids.Where((_,i)=>i%2==0))s.DeleteEntity(id);
        Assert.Equal(ids.Where((_,i)=>i%2!=0).ToArray(),s.EnemyIds.ToArray());
        Assert.Equal(ids.ToArray(),clone.EnemyIds.ToArray());
        clone.CopyFrom(s); CombatStateAudit.Equal(s,clone);
        int added=clone.CreateCreature(EntityType.Enemy,0,100);
        Assert.Equal(added,clone.EnemyIds[^1]); Assert.Equal(20,s.EnemyIds.Length);
        clone.CopyFrom(s); CombatStateAudit.Equal(s,clone);
    }
    [Fact] public void LegalTargetsExcludeZeroHpAndPreserveOrder()
    {
        var s=new CombatState(); s.CreateCreature(EntityType.Player,0,80);
        int a=s.CreateCreature(EntityType.Enemy,0,100), b=s.CreateCreature(EntityType.Enemy,0,100), c=s.CreateCreature(EntityType.Enemy,0,100);
        var sim=new CombatSimulator(StarterData.Create()); sim.StartCombat(s);
        int card=s.CreateCard((int)CardId.Strike,PileType.Hand);
        s.Creature(b).Hp=0;
        Assert.Equal(new[]{a,c},CombatStateAudit.Actions(sim,s).Where(x=>x.Type==ActionType.PlayCard&&x.CardId==card).Select(x=>x.TargetId).ToArray());
        s.DeleteEntity(a); s.Creature(b).Hp=100;
        Assert.Equal(new[]{b,c},CombatStateAudit.Actions(sim,s).Where(x=>x.Type==ActionType.PlayCard&&x.CardId==card).Select(x=>x.TargetId).ToArray());
    }
}
