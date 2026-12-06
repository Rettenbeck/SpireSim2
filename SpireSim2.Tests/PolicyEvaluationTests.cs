using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class PolicyEvaluationTests
{
    [Fact] public void ReplansAndPreservesRoot()
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1); root.CreateCreature(EntityType.Enemy, 0, 12);
        sim.StartCombat(root);
        root.CreateCard((int)CardId.Strike, PileType.Hand); root.CreateCard((int)CardId.Strike, PileType.Hand);
        var snapshot = root.Clone(); var runner = new CombatPolicyEvaluation(sim);
        var r = runner.Run(root, 600, 123);
        Assert.Equal(PolicyOutcome.Victory, r.Outcome); Assert.Equal(1d, r.Fitness!.Value);
        Assert.Equal(2, r.Actions); Assert.Equal(2, r.Searches); Assert.Equal(1200L, r.CompletedIterations);
        var again = runner.Run(root, 600, 123);
        Assert.Equal(r with { SearchTime = TimeSpan.Zero, Elapsed = TimeSpan.Zero }, again with { SearchTime = TimeSpan.Zero, Elapsed = TimeSpan.Zero });
        CombatStateAudit.Equal(snapshot, root);
    }
    [Fact] public void RandomBaselineMatchesRolloutAndLimitsAreNotLosses()
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1); root.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(root); root.CreateCard((int)CardId.Strike, PileType.Hand);
        var snapshot = root.Clone(); var runner = new CombatPolicyEvaluation(sim);
        var rng = new Pcg32(123, 17);
        var expected = new RandomRollout(sim).Run(root, new HpEvaluator(), 1, ref rng);
        var actual = runner.Run(root, 0, 123);
        Assert.Equal(expected.Fitness, actual.Fitness); Assert.Equal(expected.Actions, actual.Actions);
        Assert.Equal(expected.RemainingHp, actual.Hp); Assert.Equal(0, actual.Searches);
        foreach (int budget in new[] { 0, 600 }) {
            var cutoff = runner.Run(root, budget, 123, 0);
            Assert.Equal(PolicyOutcome.ActionLimit, cutoff.Outcome); Assert.Null(cutoff.Fitness); Assert.Equal(0, cutoff.Actions);
        }
        CombatStateAudit.Equal(snapshot, root);
    }
}
