using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using Xunit;

public class MctsTests
{
    private static (CombatSimulator sim, CombatState root, int card, int enemy) Setup(int enemyHp = 6)
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 1);
        int enemy = root.CreateCreature(EntityType.Enemy, 0, enemyHp);
        sim.StartCombat(root); int card = root.CreateCard((int)CardId.Strike, PileType.Hand);
        return (sim, root, card, enemy);
    }
    [Fact] public void FindsUniqueOptimumAndAccountsForEverySample()
    {
        var (sim, root, card, enemy) = Setup(); var snapshot = root.Clone();
        var r = new MonteCarloTreeSearch(sim).Search(new(root, new(600), new HpEvaluator()));
        Assert.Equal(new CombatAction(ActionType.PlayCard, card, enemy), r.Recommendation!.Value);
        Assert.Equal(600, r.CompletedIterations); Assert.Equal(0, r.IncompleteIterations);
        Assert.Equal(600L, r.Actions); Assert.Equal(3, r.Nodes);
        Assert.Equal(600, r.RootActions.Sum(a => a.Visits)); Assert.Equal(600, r.Wins + r.Losses);
        Assert.Equal(-1d, r.RootActions[0].MeanFitness!.Value); Assert.Equal(1d, r.MeanFitness!.Value);
        Assert.Equal(MctsStopReason.IterationLimit, r.StopReason); CombatStateAudit.Equal(snapshot, root);
    }
    [Fact] public void MultiActionRecommendationMatchesExactBranchValuesAcrossSeeds()
    {
        var (sim, root, _, _) = Setup(12);
        root.CreateCard((int)CardId.Strike, PileType.Hand);
        root.CreateCard((int)CardId.Defend, PileType.Hand);
        var eval = new HpEvaluator(); var dfs = new DepthFirstSearch(sim);
        var exact = dfs.Search(new(root, new(16), eval));
        Assert.Equal(SearchStatus.Optimal, exact.Status); Assert.Equal(1d, exact.Fitness!.Value);
        var search = new MonteCarloTreeSearch(sim); var snapshot = root.Clone();
        for (ulong seed = 0; seed < 8; seed++)
        {
            var r = search.Search(new(root, new(600), eval, seed));
            Assert.NotNull(r.Recommendation);
            var child = root.Clone(); sim.ApplyAction(child, r.Recommendation!.Value);
            var branch = dfs.Search(new(child, new(16), eval));
            Assert.Equal(SearchStatus.Optimal, branch.Status); Assert.Equal(exact.Fitness, branch.Fitness);
            Assert.Equal(600, r.CompletedIterations); Assert.Equal(600, r.RootActions.Sum(a => a.Visits));
            CombatStateAudit.Equal(snapshot, root);
        }
    }
    [Fact] public void FixedSeedReproducesTreeStatistics()
    {
        var (sim, root, _, _) = Setup(12); root.CreateCard((int)CardId.Strike, PileType.Hand);
        var search = new MonteCarloTreeSearch(sim); var request = new MctsRequest(root, new(100), new HpEvaluator(), 9);
        var a = search.Search(request); var b = search.Search(request);
        Assert.Equal(a.Recommendation, b.Recommendation); Assert.Equal(a.RootActions, b.RootActions);
        Assert.Equal(a.Actions, b.Actions); Assert.Equal(a.Nodes, b.Nodes); Assert.Equal(a.Wins, b.Wins);
    }
    [Fact] public void CutoffDoesNotInventRewardOrVisit()
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 20); root.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(root);
        var search = new MonteCarloTreeSearch(sim);
        var r = search.Search(new(root, new(600, MaxTrajectoryActions: 1), new HpEvaluator()));
        Assert.Equal(MctsStopReason.TrajectoryLimit, r.StopReason); Assert.Equal(1L, r.Actions);
        Assert.Equal(1, r.IncompleteIterations); Assert.Equal(0, r.CompletedIterations);
        Assert.Null(r.Recommendation); Assert.Null(Assert.Single(r.RootActions).MeanFitness);
        Assert.Equal(0, r.RootActions[0].Visits);
        r = search.Search(new(root, new(600, MaxActions: 1), new HpEvaluator()));
        Assert.Equal(MctsStopReason.ActionBudget, r.StopReason); Assert.Equal(1L, r.Actions);
    }
    [Fact] public void BudgetCancellationAndTerminalRootAreExplicit()
    {
        var (sim, root, card, enemy) = Setup(); var search = new MonteCarloTreeSearch(sim); var eval = new HpEvaluator();
        var r = search.Search(new(root, new(600, MaxActions: 1), eval));
        Assert.Equal(1, r.CompletedIterations); Assert.Equal(1L, r.Actions); Assert.Equal(MctsStopReason.ActionBudget, r.StopReason);
        r = search.Search(new(root, new(), eval), new CancellationToken(true));
        Assert.Equal(MctsStopReason.Cancelled, r.StopReason); Assert.Null(r.Recommendation); Assert.Equal(0L, r.Actions);
        r = search.Search(new(root, new(TimeLimit: TimeSpan.Zero), eval));
        Assert.Equal(MctsStopReason.TimeLimit, r.StopReason); Assert.Equal(0L, r.Actions);
        sim.ApplyAction(root, new(ActionType.PlayCard, card, enemy));
        r = search.Search(new(root, new(0), eval));
        Assert.Equal(MctsStopReason.TerminalRoot, r.StopReason); Assert.Equal(1d, r.MeanFitness!.Value); Assert.Null(r.Recommendation);
    }
    [Fact] public void PendingDecisionAndWideRootAreSupported()
    {
        var sim = new CombatSimulator(StarterData.Create()); var root = new CombatState(42);
        root.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < 40; i++) root.CreateCreature(EntityType.Enemy, 0, 100);
        sim.StartCombat(root); root.CreateCard((int)CardId.Strike, PileType.Hand);
        var search = new MonteCarloTreeSearch(sim); var eval = new HpEvaluator();
        var r = search.Search(new(root, new(1, MaxTrajectoryActions: 1), eval));
        Assert.Equal(41, r.RootActions.Length);
        int pact = root.CreateCard((int)CardId.BurningPact, PileType.Hand);
        sim.ApplyAction(root, new(ActionType.PlayCard, pact));
        Assert.NotEqual(DecisionType.None, root.PendingDecision.Type);
        var snapshot = root.Clone(); var legal = CombatStateAudit.Actions(sim, root);
        r = search.Search(new(root, new(1, MaxTrajectoryActions: 1), eval));
        Assert.Equal(legal, r.RootActions.Select(a => a.Action).ToArray()); CombatStateAudit.Equal(snapshot, root);
    }
}
