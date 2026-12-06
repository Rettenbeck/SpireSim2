using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class RolloutTests
{
    private static (CombatSimulator sim, CombatState root, int card, int enemy) Setup()
    {
        var sim = new CombatSimulator(StarterData.Create());
        var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1);
        int enemy = root.CreateCreature(EntityType.Enemy, 0, 6);
        sim.StartCombat(root);
        int card = root.CreateCard((int)CardId.Strike, PileType.Hand);
        return (sim, root, card, enemy);
    }

    [Fact] public void MatchesIndependentUniformSelectionAndPreservesRoot()
    {
        var (sim, root, _, _) = Setup();
        var snapshot = root.Clone();
        var rollout = new RandomRollout(sim);
        var evaluator = new HpEvaluator();
        int wins = 0, losses = 0;
        for (ulong seed = 0; seed < 128; seed++)
        {
            var rng = new Pcg32(seed, 17); var expectedRng = rng;
            var expected = root.Clone();
            var legal = CombatStateAudit.Actions(sim, expected);
            sim.ApplyAction(expected, legal[expectedRng.NextInt(legal.Length)]);
            var result = rollout.Run(root, evaluator, 1, ref rng, 1);
            Assert.Equal(1, result.Actions);
            Assert.Equal(evaluator.Evaluate(expected, 1), result.Fitness!.Value);
            Assert.Equal(expected.Creature(expected.PlayerId).Hp, result.RemainingHp);
            Assert.Equal(expected.Turn - root.Turn, result.Turns);
            Assert.Equal(expectedRng.NextUInt(), rng.NextUInt());
            if (expected.Outcome == CombatOutcome.Victory) { Assert.Equal(RolloutStatus.Victory, result.Status); wins++; }
            else { Assert.Equal(RolloutStatus.Defeat, result.Status); losses++; }
            CombatStateAudit.Equal(snapshot, root);
        }
        Assert.True(wins > 0 && losses > 0);
    }

    [Fact] public void LimitAndCancellationDoNotInventFitnessOrConsumeRng()
    {
        var (sim, root, _, _) = Setup();
        var rollout = new RandomRollout(sim); var evaluator = new HpEvaluator();
        var rng = new Pcg32(42, 17); var expected = rng;
        var limited = rollout.Run(root, evaluator, 1, ref rng, 0);
        Assert.Equal(RolloutStatus.ActionLimit, limited.Status); Assert.Null(limited.Fitness); Assert.Equal(0, limited.Actions);
        var cancelled = rollout.Run(root, evaluator, 1, ref rng, 512, new CancellationToken(true));
        Assert.Equal(RolloutStatus.Cancelled, cancelled.Status); Assert.Null(cancelled.Fitness); Assert.Equal(0, cancelled.Actions);
        Assert.Equal(expected.NextUInt(), rng.NextUInt());
    }

    [Fact] public void TerminalRootUsesSearchRootNormalizationWithoutActions()
    {
        var (sim, root, card, enemy) = Setup();
        sim.ApplyAction(root, new(ActionType.PlayCard, card, enemy));
        var rng = new Pcg32(42, 17); var expected = rng;
        var result = new RandomRollout(sim).Run(root, new HpEvaluator(), 2, ref rng, 0);
        Assert.Equal(RolloutStatus.Victory, result.Status); Assert.Equal(0.5, result.Fitness!.Value);
        Assert.Equal(0, result.Actions); Assert.Equal(0, result.Turns);
        Assert.Equal(expected.NextUInt(), rng.NextUInt());
    }

    [Fact] public void PendingSelectionAndBufferGrowthMatchManualTrajectory()
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 80);
        root.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(root);
        int pact = root.CreateCard((int)CardId.BurningPact, PileType.Hand);
        root.CreateCard((int)CardId.Defend, PileType.Hand);
        sim.ApplyAction(root, new(ActionType.PlayCard, pact));
        Assert.NotEqual(DecisionType.None, root.PendingDecision.Type);
        var snapshot = root.Clone(); var rng = new Pcg32(9, 17); var manualRng = rng;
        var rollout = new RandomRollout(sim);
        var expected = root.Clone(); var legal = CombatStateAudit.Actions(sim, expected);
        sim.ApplyAction(expected, legal[manualRng.NextInt(legal.Length)]);
        var result = rollout.Run(root, new HpEvaluator(), 80, ref rng, 1);
        Assert.Equal(RolloutStatus.ActionLimit, result.Status); Assert.Equal(1, result.Actions);
        Assert.Equal(expected.Creature(expected.PlayerId).Hp, result.RemainingHp);
        Assert.Equal(manualRng.NextUInt(), rng.NextUInt()); CombatStateAudit.Equal(snapshot, root);
        // 40 targeted actions plus EndTurn exceed the initial 32-entry buffer.
        var wide = new CombatState(42); wide.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < 40; i++) wide.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(wide); wide.CreateCard((int)CardId.Strike, PileType.Hand);
        var actions = CombatStateAudit.Actions(sim, wide); Assert.Equal(41, actions.Length);
        ulong seed = 0; Pcg32 probe;
        do { probe = new Pcg32(seed++, 17); } while (probe.NextInt(41) < 32);
        rng = new Pcg32(seed - 1, 17); manualRng = rng;
        expected = wide.Clone(); sim.ApplyAction(expected, actions[manualRng.NextInt(41)]);
        result = rollout.Run(wide, new HpEvaluator(), 80, ref rng, 1);
        Assert.Equal(RolloutStatus.ActionLimit, result.Status); Assert.Equal(1, result.Actions);
        Assert.Equal(manualRng.NextUInt(), rng.NextUInt());
        // Reuse the grown workspace on a much smaller root.
        var (_, small, _, _) = Setup();
        var a = new Pcg32(7, 17); var b = a;
        Assert.Equal(new RandomRollout(sim).Run(small, new HpEvaluator(), 1, ref a),
            rollout.Run(small, new HpEvaluator(), 1, ref b));
    }

    [Fact] public void MultiActionRolloutMatchesManualReplayAcrossSeeds()
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 30); root.CreateCreature(EntityType.Enemy, 0, 24);
        foreach (var id in new[] { CardId.Strike, CardId.Strike, CardId.Defend, CardId.Bash, CardId.ShrugItOff })
            root.CreateCard((int)id, PileType.Draw);
        sim.StartCombat(root); var snapshot = root.Clone(); var rollout = new RandomRollout(sim); var eval = new HpEvaluator();
        for (ulong seed = 0; seed < 16; seed++)
        {
            var rng = new Pcg32(seed, 17); var manual = rng; var expected = root.Clone(); int count = 0;
            while (expected.Outcome == CombatOutcome.Ongoing && count < 64)
            {
                var legal = CombatStateAudit.Actions(sim, expected);
                sim.ApplyAction(expected, legal[manual.NextInt(legal.Length)]); count++;
            }
            var result = rollout.Run(root, eval, 30, ref rng, 64);
            Assert.Equal(count, result.Actions); Assert.Equal(expected.Turn-root.Turn, result.Turns);
            Assert.Equal(expected.Creature(expected.PlayerId).Hp, result.RemainingHp);
            Assert.Equal(expected.Outcome switch { CombatOutcome.Victory => RolloutStatus.Victory, CombatOutcome.Defeat => RolloutStatus.Defeat, _ => RolloutStatus.ActionLimit }, result.Status);
            Assert.Equal(expected.Outcome == CombatOutcome.Ongoing ? (double?)null : eval.Evaluate(expected, 30), result.Fitness);
            Assert.Equal(manual.NextUInt(), rng.NextUInt()); CombatStateAudit.Equal(snapshot, root);
        }
    }
}
