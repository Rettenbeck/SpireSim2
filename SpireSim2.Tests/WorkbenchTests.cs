using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Workbench;
using Xunit;

public class WorkbenchTests
{
    // Independent reproduction of the established console fixtures. No reference
    // to WPF or modifications to the benchmark constructors.
    private static CombatState Reference(ScenarioId scenario, ulong seed, CombatSimulator sim)
    {
        if (scenario == ScenarioId.Starter)
        {
            var starter = StarterData.CreateScenario(seed);
            sim.StartCombat(starter);
            return starter;
        }

        int enemies = scenario == ScenarioId.A ? 1 : scenario == ScenarioId.B ? 2 : 3;
        var s = new CombatState(seed);
        s.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < enemies; i++) s.CreateCreature(EntityType.Enemy, 0, scenario == ScenarioId.C ? 30 : 40);
        for (int i = 0; i < 4; i++) s.CreateCard((int)CardId.Strike, PileType.Draw);
        for (int i = 0; i < 3; i++) s.CreateCard((int)CardId.Defend, PileType.Draw);
        s.CreateCard((int)CardId.Bash, PileType.Draw);
        s.CreateCard((int)CardId.ShrugItOff, PileType.Draw);
        int pact = s.CreateCard((int)CardId.BurningPact, PileType.Draw);
        s.CreateCard((int)CardId.SwordBoomerang, PileType.Draw);
        s.CreateCard((int)CardId.FeelNoPain, PileType.Draw);
        s.ShuffleDrawPile();
        if (scenario == ScenarioId.DPending)
        {
            s.MoveCard(pact, PileType.None);
            s.MoveCard(pact, PileType.Draw);
        }
        sim.StartCombat(s);
        if (scenario == ScenarioId.DPending) sim.ApplyAction(s, new(ActionType.PlayCard, pact));
        return s;
    }

    [Theory]
    [InlineData(ScenarioId.Starter)]
    [InlineData(ScenarioId.A)]
    [InlineData(ScenarioId.B)]
    [InlineData(ScenarioId.C)]
    [InlineData(ScenarioId.D)]
    [InlineData(ScenarioId.DPending)]
    public void FixturesAndViewsMatchSimulator(ScenarioId scenario)
    {
        const ulong seed = 50;
        var sim = new CombatSimulator(StarterData.Create());
        var root = Reference(scenario, seed, sim);
        var session = new CombatSession(scenario, seed);
        CombatStateAudit.Equal(root, session.CloneState());
        var v = session.GetView();
        Assert.Equal(CombatStateAudit.Actions(sim, root), v.Actions.Select(a => a.Action).ToArray());
        Assert.Equal(root.Pile(PileType.Hand).ToArray(), v.Hand.Select(c => c.Id).ToArray());
        Assert.Equal(root.EnemyIds.ToArray(), v.Enemies.Select(e => e.Id).ToArray());
        Assert.All(v.Enemies, e => Assert.Equal(6, e.BaseAttack));
        Assert.Equal(root.PendingDecision, v.Pending);
        Assert.Equal(root.EffectCount, v.QueuedEffects);
        Assert.Equal(root.Creature(root.PlayerId).Hp, v.Player.Hp);
        foreach (var card in v.Hand)
            Assert.Equal(v.Actions.Any(a => a.Action.Type == ActionType.PlayCard && a.Action.CardId == card.Id), card.CanPlay);
        CombatStateAudit.Equal(root, session.CloneState());
    }

    [Theory]
    [InlineData(ScenarioId.D)]
    [InlineData(ScenarioId.DPending)]
    public void SessionFollowsDirectEngineAndResetIsExact(ScenarioId scenario)
    {
        var sim = new CombatSimulator(StarterData.Create());
        var session = new CombatSession(scenario, 51);
        var original = session.CloneState();
        var reference = original.Clone();
        for (int i = 0; i < 30 && reference.Outcome == CombatOutcome.Ongoing; i++)
        {
            var options = CombatStateAudit.Actions(sim, reference);
            Assert.NotEmpty(options);
            var choice = options[i % options.Length];
            Assert.True(session.TryApply(choice));
            sim.ApplyAction(reference, choice);
            CombatStateAudit.Equal(reference, session.CloneState());
        }
        session.Reset();
        CombatStateAudit.Equal(original, session.CloneState());
    }

    [Fact]
    public void PendingSelectionUsesRealContinuation()
    {
        var session = new CombatSession(ScenarioId.DPending, 50);
        var before = session.CloneState();
        var view = session.GetView();
        Assert.Equal(DecisionType.SelectCard, view.Pending.Type);
        Assert.Equal(PileType.Exhaust, view.Pending.DestinationPile);
        Assert.Single(view.Zones.Single(z => z.Pile == PileType.Play).Cards);
        Assert.NotEmpty(view.Actions);
        Assert.All(view.Actions, a => Assert.Equal(ActionType.SelectCard, a.Action.Type));
        Assert.False(session.TryApply(new(ActionType.EndTurn)));
        CombatStateAudit.Equal(before, session.CloneState());
        var chosen = view.Actions[0].Action;
        Assert.True(session.TryApply(chosen));
        var after = session.GetView();
        Assert.Equal(DecisionType.None, after.Pending.Type);
        Assert.Contains(after.Zones.Single(z => z.Pile == PileType.Exhaust).Cards, c => c.Id == chosen.CardId);
        Assert.Empty(after.Zones.Single(z => z.Pile == PileType.Play).Cards);
        Assert.Contains(after.Actions, a => a.Action.Type == ActionType.EndTurn);
    }

    [Fact]
    public void DrawOrderToggleDoesNotMutateAndSnapshotsAreDetached()
    {
        var session = new CombatSession(ScenarioId.D, 50);
        var before = session.CloneState();
        var ordinary = session.GetView().Zones.Single(z => z.Pile == PileType.Draw).Cards;
        var debug = session.GetView(true).Zones.Single(z => z.Pile == PileType.Draw).Cards;
        Assert.Equal(before.Pile(PileType.Draw).ToArray().Reverse().ToArray(), debug.Select(c => c.Id).ToArray());
        Assert.Equal(ordinary.OrderBy(c => c.Name, StringComparer.Ordinal).ThenBy(c => c.Id).ToArray(), ordinary.ToArray());
        Assert.Equal(ordinary.Select(c => c.Id).Order().ToArray(), debug.Select(c => c.Id).Order().ToArray());
        var detached = session.CloneState();
        detached.Player.Energy = 99;
        detached.DrawTop();
        CombatStateAudit.Equal(before, session.CloneState());
    }

    [Fact]
    public void TargetedActionRetainsExactEntityIdentity()
    {
        var session = new CombatSession(ScenarioId.D, 50);
        // Wait for a targeted attack if the initial hand lacks one.
        for (int i = 0; i < 3 && !session.GetView().Actions.Any(a => a.Action.TargetId >= 0); i++)
            Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var v = session.GetView();
        var action = v.Actions.First(a => a.Action.Type == ActionType.PlayCard && a.Action.TargetId >= 0).Action;
        var alternatives = v.Actions.Where(a => a.Action.CardId == action.CardId && a.Action.Type == ActionType.PlayCard).ToArray();
        Assert.Equal(v.Enemies.Count, alternatives.Length);
        Assert.Equal(alternatives.Length, alternatives.Select(a => a.Label).Distinct().Count());
        var state = session.CloneState();
        Assert.False(session.TryApply(action with { TargetId = int.MaxValue }));
        CombatStateAudit.Equal(state, session.CloneState());
        var last = alternatives[^1].Action;
        var sim = new CombatSimulator(StarterData.Create());
        sim.ApplyAction(state, last);
        Assert.True(session.TryApply(last));
        CombatStateAudit.Equal(state, session.CloneState());
    }

    [Fact]
    public void DefeatDisablesAllActionsAndResetRestoresThem()
    {
        var session = new CombatSession(ScenarioId.D, 50);
        for (int i = 0; i < 20 && session.GetView().Outcome == CombatOutcome.Ongoing; i++)
            Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var lost = session.GetView();
        Assert.Equal(CombatOutcome.Defeat, lost.Outcome);
        Assert.Empty(lost.Actions);
        Assert.Equal(0, lost.Player.Hp);
        Assert.False(session.TryApply(new(ActionType.EndTurn)));
        session.Reset();
        Assert.Equal(CombatOutcome.Ongoing, session.GetView().Outcome);
        Assert.NotEmpty(session.GetView().Actions);
    }

    [Fact]
    public void VictoryDisablesAllActionsAndRemovedEnemyIsNotDisplayed()
    {
        var session = new CombatSession(ScenarioId.Starter, 42);
        for (int i = 0; i < 100 && session.GetView().Outcome == CombatOutcome.Ongoing; i++)
        {
            var actions = session.GetView().Actions;
            var attack = actions.FirstOrDefault(a => a.Action.Type == ActionType.PlayCard && a.Action.TargetId >= 0);
            var choice = attack?.Action ?? new CombatAction(ActionType.EndTurn);
            Assert.True(session.TryApply(choice));
        }
        var won = session.GetView();
        Assert.Equal(CombatOutcome.Victory, won.Outcome);
        Assert.Empty(won.Enemies);
        Assert.Empty(won.Actions);
        Assert.False(session.TryApply(new(ActionType.EndTurn)));
    }

    [Fact]
    public void LoadAndResetTrackNewFixtureAndFailedLoadKeepsOldState()
    {
        var session = new CombatSession(ScenarioId.A, 50);
        session.Load(ScenarioId.DPending, 66);
        Assert.Equal(ScenarioId.DPending, session.Scenario);
        Assert.Equal(66UL, session.Seed);
        var root = session.CloneState();
        Assert.Throws<ArgumentOutOfRangeException>(() => session.Load((ScenarioId)999, 123));
        Assert.Equal(ScenarioId.DPending, session.Scenario);
        Assert.Equal(66UL, session.Seed);
        CombatStateAudit.Equal(root, session.CloneState());
        Assert.True(session.TryApply(session.GetView().Actions[0].Action));
        session.Reset();
        CombatStateAudit.Equal(root, session.CloneState());
    }
}
