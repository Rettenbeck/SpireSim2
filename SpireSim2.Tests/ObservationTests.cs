using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class ObservationTests
{
    private static (CombatSimulator sim, CombatState state) Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var s = new CombatState(42);
        s.CreateCreature(EntityType.Player, 0, 80);
        s.CreateCreature(EntityType.Enemy, 0, 40);
        sim.StartCombat(s);
        s.CreateCard((int)CardId.Strike, PileType.Hand);
        s.CreateCard((int)CardId.Defend, PileType.Discard);
        s.CreateCard((int)CardId.Strike, PileType.Draw, true);
        s.CreateCard((int)CardId.Defend, PileType.Draw);
        s.CreateCard((int)CardId.Bash, PileType.Draw);
        return (sim, s);
    }
    [Fact] public void HiddenOrderAndRngDoNotAffectSamples()
    {
        var (sim, a) = Setup(); var b = a.Clone();
        int first = b.Pile(PileType.Draw)[0]; b.MoveCard(first, PileType.None); b.MoveCard(first, PileType.Draw);
        b.DeckRng = new Pcg32(99, 1); b.EnemyRng = new Pcg32(99, 2); b.EffectRng = new Pcg32(99, 3);
        var oa = new CombatObservation(sim, a); var ob = new CombatObservation(sim, b);
        Assert.Equal(oa.UnknownDrawCards.ToArray(), ob.UnknownDrawCards.ToArray());
        for (ulong seed = 0; seed < 32; seed++) CombatStateAudit.Equal(oa.Sample(seed), ob.Sample(seed));
    }
    [Fact] public void SamplesPreserveKnownPositionAndVisibleState()
    {
        var (sim, s) = Setup(); var before = s.Clone();
        int top = s.Pile(PileType.Draw)[^1];
        var o = new CombatObservation(sim, s, new Dictionary<int,int>{{2,top}});
        Assert.True(o.TryGetKnownDrawCard(2, out int known)); Assert.Equal(top, known);
        Assert.False(o.TryGetKnownDrawCard(0, out _));
        var orders = new HashSet<int>();
        for (ulong seed = 0; seed < 64; seed++)
        {
            var sample = o.Sample(seed); CombatStateAudit.Validate(sim, sample);
            Assert.Equal(top, sample.Pile(PileType.Draw)[^1]); orders.Add(sample.Pile(PileType.Draw)[0]);
            Assert.Equal(CombatStateAudit.Actions(sim, s), CombatStateAudit.Actions(sim, sample));
            Assert.Equal(s.Pile(PileType.Hand).ToArray(), sample.Pile(PileType.Hand).ToArray());
            Assert.Equal(s.Pile(PileType.Discard).ToArray(), sample.Pile(PileType.Discard).ToArray());
            Assert.Equal(s.Player, sample.Player);
            Assert.Equal(s.Pile(PileType.Draw).ToArray().OrderBy(x=>x), sample.Pile(PileType.Draw).ToArray().OrderBy(x=>x));
            foreach (int id in s.Pile(PileType.Draw)) Assert.Equal(s.Card(id), sample.Card(id));
        }
        Assert.Equal(2, orders.Count); CombatStateAudit.Equal(before, s);
    }
    [Fact] public void AllSixPermutationsAreReachable()
    {
        var (sim,s) = Setup(); var o = new CombatObservation(sim,s);
        var orders = new HashSet<string>();
        for (ulong seed=0;seed<128;seed++) orders.Add(string.Join(",",o.Sample(seed).Pile(PileType.Draw).ToArray()));
        Assert.Equal(6,orders.Count);
    }
    [Fact] public void ObservationAndSamplesAreIndependent()
    {
        var (sim,s) = Setup(); var o = new CombatObservation(sim,s); var expected = o.Sample(7);
        s.DrawTop(); var sample = o.Sample(7); sample.DrawTop();
        CombatStateAudit.Equal(expected,o.Sample(7));
    }
    [Fact] public void RejectsContradictoryKnowledgeAndUnsettledRoots()
    {
        var (sim,s) = Setup();
        Assert.Throws<ArgumentException>(()=>new CombatObservation(sim,s,new Dictionary<int,int>{{0,-1}}));
        Assert.Throws<ArgumentException>(()=>new CombatObservation(sim,new CombatState()));
        sim.BeginAction(s,new CombatAction(ActionType.EndTurn));
        Assert.Throws<ArgumentException>(()=>new CombatObservation(sim,s));
    }
}
