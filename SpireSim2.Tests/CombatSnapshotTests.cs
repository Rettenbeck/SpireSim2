using System.Text.Json.Nodes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;
using SpireSim2.Workbench;
using Xunit;

public class CombatSnapshotTests
{
    private static readonly SpireSim2.Core.GameData Data = StarterData.Create();
    private static CombatSimulator Simulator() => new(Data);
    private static ExactStateKey Key(CombatState s) => new ExactStateKeyBuffer().CreateProbe(s).Freeze();
    private static void Equal(CombatState a, CombatState b)
    {
        CombatStateAudit.Equal(a, b);
        Assert.Equal(Key(a), Key(b)); // includes typed cursors and order of raw attributes
    }
    private static CombatSnapshotDocument JsonRoundTrip(CombatSnapshotDocument snapshot)
    {
        string json = CombatSnapshotJson.Serialize(snapshot);
        var parsed = CombatSnapshotJson.Deserialize(json);
        Assert.Equal(json, CombatSnapshotJson.Serialize(parsed));
        return parsed;
    }
    private static CombatState RoundTrip(CombatState s)
    {
        var restored = CombatState.RestoreSnapshot(s.CaptureSnapshot(), Data);
        Equal(s, restored);
        return restored;
    }

    [Theory]
    [InlineData(ScenarioId.Starter)]
    [InlineData(ScenarioId.A)]
    [InlineData(ScenarioId.B)]
    [InlineData(ScenarioId.C)]
    [InlineData(ScenarioId.D)]
    [InlineData(ScenarioId.DPending)]
    public void BuiltInSessionAndDeterministicContinuation(ScenarioId scenario)
    {
        var a = new CombatSession(scenario, ulong.MaxValue);
        var initial = a.CloneState();
        // Keep DPending suspended at the actual selection boundary.
        if (scenario != ScenarioId.DPending)
        {
            for (int i = 0; i < 3 && a.GetView().Outcome == CombatOutcome.Ongoing; i++)
            {
                var options = a.GetView().Actions;
                Assert.True(a.TryApply(options[^1].Action));
            }
        }
        var b = new CombatSession();
        b.LoadSnapshot(JsonRoundTrip(a.CaptureSnapshot()));
        Assert.Equal(scenario, b.Scenario);
        Assert.Equal(ulong.MaxValue, b.Seed);
        Assert.Equal(a.CanExportScenario, b.CanExportScenario);
        Equal(a.CloneState(), b.CloneState());
        for (int i = 0; i < 60 && a.GetView().Outcome == CombatOutcome.Ongoing; i++)
        {
            var choices = a.GetView().Actions.Select(x => x.Action).ToArray();
            Assert.Equal(choices, b.GetView().Actions.Select(x => x.Action).ToArray());
            Assert.NotEmpty(choices);
            var choice = choices[i % choices.Length];
            Assert.True(a.TryApply(choice));
            Assert.True(b.TryApply(choice));
            Equal(a.CloneState(), b.CloneState());
        }
        a.Reset();
        b.Reset();
        Equal(initial, a.CloneState());
        Equal(initial, b.CloneState());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CustomRecipePendingAndResetPreserveActualWorld(bool upgraded)
    {
        var a = new CombatSession();
        var recipe = ScenarioCatalog.CreateEditable(ScenarioId.A, 123) with
        {
            Name = "Snapshot laboratory", ShuffleDeck = false,
            Deck = [new(CardId.Strike), new(CardId.Defend), new(CardId.InfernalBlade, true),
                new(CardId.Rampage), new(CardId.BurningPact, upgraded), new(CardId.Defend)],
            StartingBuffs = [new(BuffId.FeelNoPain, 3), new(BuffId.DarkEmbrace, 1)],
            Enemies = [new(300, 300)]
        };
        a.Load(recipe);
        var initial = a.CloneState();
        var pact = a.GetView().Hand.Single(c => c.Name.StartsWith("Burning Pact")).Id;
        Assert.True(a.TryApply(new(ActionType.PlayCard, pact)));
        Assert.Equal(DecisionType.SelectCard, a.GetView().Pending.Type);
        var doc = JsonRoundTrip(a.CaptureSnapshot());
        var b = new CombatSession();
        b.LoadSnapshot(doc);
        Assert.Equal("Snapshot laboratory", b.ScenarioName);
        Equal(a.CloneState(), b.CloneState());
        Assert.Equal(ScenarioJson.Serialize(recipe), ScenarioJson.Serialize(b.GetInitialScenario()));
        var choice = a.GetView().Actions[0].Action;
        Assert.True(a.TryApply(choice)); Assert.True(b.TryApply(choice));
        Equal(a.CloneState(), b.CloneState());
        Assert.True(b.GetView().QueuedEffects == 0);
        // Initial and current are independent of DTO storage including nested recipe arrays.
        doc.Initial.Entities[0] = default;
        doc.Current.Piles[(int)PileType.Hand][0] = -1;
        doc.InitialScenario!.Deck[0] = new(CardId.Bash);
        Equal(a.CloneState(), b.CloneState());
        b.Reset();
        Equal(initial, b.CloneState());
        Assert.Equal(ScenarioJson.Serialize(recipe), ScenarioJson.Serialize(b.GetInitialScenario()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TerminalSessionsRestoreOutcomeAndReset(bool win)
    {
        var a = new CombatSession(win ? ScenarioId.Starter : ScenarioId.D, 42);
        var initial = a.CloneState();
        for (int i = 0; i < 100 && a.GetView().Outcome == CombatOutcome.Ongoing; i++)
        {
            var attack = win ? a.GetView().Actions.FirstOrDefault(x => x.Action.TargetId >= 0) : null;
            Assert.True(a.TryApply(attack?.Action ?? new CombatAction(ActionType.EndTurn)));
        }
        Assert.Equal(win ? CombatOutcome.Victory : CombatOutcome.Defeat, a.GetView().Outcome);
        var b = new CombatSession();
        b.LoadSnapshot(JsonRoundTrip(a.CaptureSnapshot()));
        Equal(a.CloneState(), b.CloneState());
        Assert.Empty(b.GetView().Actions);
        Assert.False(b.TryApply(new(ActionType.EndTurn)));
        b.Reset();
        Equal(initial, b.CloneState());
    }

    [Fact]
    public void TombstonesSlotsAttributesSubscribersAndRandomStreams()
    {
        var sim = Simulator();
        var s = new CombatState(ulong.MaxValue);
        int p = s.CreateCreature(EntityType.Player, 0, 80);
        int deadEnemy = s.CreateCreature(EntityType.Enemy, 0, 20);
        int liveEnemy = s.CreateCreature(EntityType.Enemy, 0, 200);
        int deadCard = s.CreateCard((int)CardId.Strike, PileType.Draw);
        s.CreateOwned(EntityType.Modifier, 0, deadCard, 17);
        s.DeleteEntity(deadCard);
        s.DeleteEntity(deadEnemy);
        int card = s.CreateCard((int)CardId.HowlFromBeyond, PileType.Hand, true);
        int other = s.CreateCard((int)CardId.HowlFromBeyond, PileType.Exhaust);
        s.CreateOwned(EntityType.Relic, (int)RelicId.PenNib, p, 8);
        s.CreateOwned(EntityType.Enhancement, (int)EnhancementId.Discount, card, 2);
        s.CreateOwned(EntityType.Potion, 0, p, 1); // opaque slot, no potion gameplay implied
        s.CreateCreature(EntityType.Pet, 0, 10); // opaque creature slot
        int removedBuff = s.CreateOwned(EntityType.Buff, (int)BuffId.Plating, p, 2);
        s.DeleteEntity(removedBuff);
        sim.StartCombat(s);
        // Transform re-registers the original ID at the END of the subscriber list.
        sim.TransformCard(s, card, CardId.HowlFromBeyond, true);
        sim.CreateOwned(s, EntityType.Enhancement, (int)EnhancementId.Discount, card, 2);
        Assert.Equal(new[] { other, card }, s.Subscribers(EventType.OnTurnEnd).ToArray());
        s.Attributes(card).GetOrAdd(AttributeType.Replay) = 2;
        s.Attributes(card).GetOrAdd(AttributeType.BonusDamage) = -5;
        s.Attributes(card).GetOrAdd(AttributeType.EnergyCost) = 0;
        s.Attributes(card).Remove(AttributeType.Replay); // swap-removal order
        s.Attributes(card).GetOrAdd(AttributeType.Replay) = 1;
        s.Player.Stars = 4;
        s.DeckRng = new Pcg32(ulong.MaxValue, 41);
        s.EnemyRng = new Pcg32(ulong.MaxValue, 42);
        s.EffectRng = new Pcg32(ulong.MaxValue, 43);
        s.DeckRng.NextUInt(); s.EnemyRng.NextUInt(); s.EffectRng.NextUInt();
        var captured = s.CaptureSnapshot();
        var document = new CombatSession().CaptureSnapshot() with { Current = captured };
        var parsed = JsonRoundTrip(document);
        var restored = CombatState.RestoreSnapshot(parsed.Current, Data);
        Equal(s, restored);
        // Capture and restoration must both detach arrays, not only top-level objects.
        captured.Attributes[card][0].Value = 1234;
        captured.Entities[card] = default;
        parsed.Current.Subscribers[(int)EventType.OnTurnEnd][0] = -1;
        parsed.Current.Cards[s.GetEntity(card).DataIndex].Upgraded = false;
        Equal(s, restored);
        var a = s.CreateCard((int)CardId.Bash);
        var b = restored.CreateCard((int)CardId.Bash);
        Assert.Equal(a, b); Assert.Equal(s.GetEntity(a).DataIndex, restored.GetEntity(b).DataIndex);
        Assert.Equal(s.CreateCreature(EntityType.Enemy, 0, 100), restored.CreateCreature(EntityType.Enemy, 0, 100));
        Assert.Equal(sim.ApplyBuff(s, liveEnemy, (int)BuffId.Plating, 1), sim.ApplyBuff(restored, liveEnemy, (int)BuffId.Plating, 1));
        Equal(s, restored);
    }

    [Fact]
    public void MidEffectStackRoundTripsEveryStepIncludingRandomAndReactionPayload()
    {
        var sim = Simulator();
        var s = new CombatState(99);
        int p = s.CreateCreature(EntityType.Player, 0, 80);
        int e = s.CreateCreature(EntityType.Enemy, 0, 200);
        s.CreateCreature(EntityType.Enemy, 0, 200);
        s.CreateOwned(EntityType.Buff, (int)BuffId.Thorns, e, 2);
        s.CreateOwned(EntityType.Relic, (int)RelicId.PenNib, p, 4);
        sim.StartCombat(s);
        int attack = s.CreateCard((int)CardId.SwordBoomerang, PileType.Hand);
        s.Attributes(attack).GetOrAdd(AttributeType.Replay) = 1;
        sim.BeginAction(s, new(ActionType.PlayCard, attack));
        bool seenReaction = false;
        for (int step = 0; s.EffectCount > 0 && step < 100; step++)
        {
            var t = RoundTrip(s);
            seenReaction |= s.Effects.ToArray().Any(x => x.Type == EffectType.InvokeEventHandler && x.Event.IsAttack);
            Assert.True(sim.ResolveNext(s));
            Assert.True(sim.ResolveNext(t));
            Equal(s, t);
        }
        Assert.True(seenReaction);
        Assert.Equal(0, s.EffectCount);
        Assert.Equal(PileType.Discard, s.Card(attack).Pile);
    }

    [Fact]
    public void CascadeNestedChoiceAndReservedFinalizersRoundTripWithJson()
    {
        var sim = Simulator();
        var s = new CombatState(55);
        s.CreateCreature(EntityType.Player, 0, 80);
        s.CreateCreature(EntityType.Enemy, 0, 200);
        sim.StartCombat(s);
        int strike = s.CreateCard((int)CardId.Strike, PileType.Draw);
        int pact = s.CreateCard((int)CardId.BurningPact, PileType.Draw);
        int defend = s.CreateCard((int)CardId.Defend, PileType.Hand);
        int cascade = s.CreateCard((int)CardId.Cascade, PileType.Hand);
        sim.ApplyAction(s, new(ActionType.PlayCard, cascade));
        Assert.Equal(DecisionType.SelectCard, s.PendingDecision.Type);
        Assert.True(s.Pile(PileType.Play).Contains(strike));
        Assert.True(s.Pile(PileType.Play).Contains(pact));
        Assert.True(s.Effects.ToArray().Count(e => e.Type == EffectType.FinalizeReservedCard) >= 2);
        var doc = new CombatSession().CaptureSnapshot() with { Current = s.CaptureSnapshot() };
        var parsed = JsonRoundTrip(doc);
        var t = CombatState.RestoreSnapshot(parsed.Current, Data);
        Equal(s, t);
        sim.ApplyAction(s, new(ActionType.SelectCard, defend));
        sim.ApplyAction(t, new(ActionType.SelectCard, defend));
        Equal(s, t);
        Assert.Empty(s.Pile(PileType.Play).ToArray());
    }

    [Fact]
    public void UpgradeDecisionRoundTripsAndResumes()
    {
        var sim = Simulator();
        var s = new CombatState(3);
        s.CreateCreature(EntityType.Player, 0, 80);
        s.CreateCreature(EntityType.Enemy, 0, 200);
        sim.StartCombat(s);
        int arm = s.CreateCard((int)CardId.Armaments, PileType.Hand);
        int strike = s.CreateCard((int)CardId.Strike, PileType.Hand);
        sim.ApplyAction(s, new(ActionType.PlayCard, arm));
        Assert.True(s.PendingDecision.Upgrade);
        var doc = new CombatSession().CaptureSnapshot() with { Current = s.CaptureSnapshot() };
        var t = CombatState.RestoreSnapshot(JsonRoundTrip(doc).Current, Data);
        sim.ApplyAction(s, new(ActionType.SelectCard, strike));
        sim.ApplyAction(t, new(ActionType.SelectCard, strike));
        Equal(s, t);
        Assert.True(t.Card(strike).Upgraded);
    }

    [Fact]
    public void QueuedHistoricalDeadTargetRemainsValid()
    {
        var sim = Simulator();
        var s = new CombatState(52);
        s.CreateCreature(EntityType.Player, 0, 80);
        int dead = s.CreateCreature(EntityType.Enemy, 0, 1);
        s.CreateCreature(EntityType.Enemy, 0, 200);
        sim.StartCombat(s);
        int strike = s.CreateCard((int)CardId.Strike, PileType.Hand);
        s.Attributes(strike).GetOrAdd(AttributeType.Replay) = 1;
        sim.BeginAction(s, new(ActionType.PlayCard, strike, dead));
        while (s.IsAlive(dead)) Assert.True(sim.ResolveNext(s));
        Assert.Contains(s.Effects.ToArray(), e => e.TargetId == dead);
        var t = RoundTrip(s);
        sim.ResolveUntilDecision(s); sim.ResolveUntilDecision(t);
        Equal(s, t);
    }

    [Fact]
    public void RandomGenerationAndReshuffleAfterJsonLoadRemainExact()
    {
        var sim = Simulator();
        var s = new CombatState(ulong.MaxValue);
        s.CreateCreature(EntityType.Player, 0, 80);
        s.CreateCreature(EntityType.Enemy, 0, 200);
        s.CreateCreature(EntityType.Enemy, 0, 200);
        sim.StartCombat(s);
        int blade = s.CreateCard((int)CardId.InfernalBlade, PileType.Hand, true);
        int boomerang = s.CreateCard((int)CardId.SwordBoomerang, PileType.Hand);
        for (int i = 0; i < 7; i++) s.CreateCard((int)CardId.Defend, PileType.Discard);
        var doc = new CombatSession().CaptureSnapshot() with { Current = s.CaptureSnapshot() };
        var t = CombatState.RestoreSnapshot(JsonRoundTrip(doc).Current, Data);
        var before = s.CaptureSnapshot();
        foreach (var action in new CombatAction[] { new(ActionType.PlayCard, blade),
                     new(ActionType.PlayCard, boomerang), new(ActionType.EndTurn) })
        {
            sim.ApplyAction(s, action); sim.ApplyAction(t, action);
            Equal(s, t);
        }
        Assert.True(s.EntityCount > before.Entities.Length);
        Assert.NotEqual(before.EffectRng, s.CaptureSnapshot().EffectRng);
        Assert.NotEqual(before.DeckRng, s.CaptureSnapshot().DeckRng);
    }

    [Fact]
    public void JsonPreservesNonDefaultQueuedEventPayload()
    {
        // Explicit lab continuation on top of a genuine suspended selection:
        // this exercises the wire representation of every nested event scalar.
        var sim = Simulator();
        var session = new CombatSession(ScenarioId.DPending, 50);
        var s = session.CloneState();
        int listener = sim.CreateOwned(s, EntityType.Relic, (int)RelicId.PenNib, s.PlayerId, 8);
        var action = CombatStateAudit.Actions(sim, s)[0];
        int card = s.CreateCard((int)CardId.Strike, PileType.Discard);
        sim.Enqueue(s, new(EffectType.InvokeEventHandler, listener, -1, 0, 0,
            new(EventType.AfterCardPlayed, s.PlayerId, s.EnemyIds[0], card, 17, true)));
        var doc = session.CaptureSnapshot() with { Current = s.CaptureSnapshot() };
        var t = CombatState.RestoreSnapshot(JsonRoundTrip(doc).Current, Data);
        Equal(s, t);
        sim.ApplyAction(s, action); sim.ApplyAction(t, action);
        Equal(s, t);
        Assert.Equal(9, t.Owned(listener).Amount);
    }

    [Fact]
    public void FileSaveOverwriteAndInvalidSaveAreAtomic()
    {
        string dir = Path.Combine(Path.GetTempPath(), "SpireSim2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "test.combat.json");
        try
        {
            var session = new CombatSession(ScenarioId.DPending, 50);
            var doc = session.CaptureSnapshot();
            CombatSnapshotJson.SaveFile(path, doc);
            Assert.Equal(CombatSnapshotJson.Serialize(doc), File.ReadAllText(path));
            Assert.True(session.TryApply(session.GetView().Actions[0].Action));
            var changed = session.CaptureSnapshot();
            CombatSnapshotJson.SaveFile(path, changed);
            var loaded = CombatSnapshotJson.LoadFile(path);
            Assert.Equal(CombatSnapshotJson.Serialize(changed), CombatSnapshotJson.Serialize(loaded));
            Assert.Throws<InvalidDataException>(() => CombatSnapshotJson.SaveFile(path, changed with { SchemaVersion = 2 }));
            Assert.Equal(CombatSnapshotJson.Serialize(changed), File.ReadAllText(path));
            Assert.Single(Directory.GetFiles(dir));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Theory]
    [InlineData("format")]
    [InlineData("version")]
    [InlineData("ruleset")]
    [InlineData("scenario")]
    [InlineData("recipe")]
    [InlineData("null-world")]
    [InlineData("slot")]
    [InlineData("cursor")]
    [InlineData("owner")]
    [InlineData("tombstone")]
    [InlineData("pile")]
    [InlineData("enemy-index")]
    [InlineData("definition")]
    [InlineData("attribute")]
    [InlineData("subscriber")]
    [InlineData("rng")]
    [InlineData("pending")]
    [InlineData("effect")]
    [InlineData("event")]
    [InlineData("terminal")]
    [InlineData("mid-effect")]
    public void InvalidLoadLeavesCurrentAndResetAndMetadataUnchanged(string error)
    {
        var session = new CombatSession(ScenarioId.DPending, 50);
        var original = session.CaptureSnapshot();
        string before = CombatSnapshotJson.Serialize(original);
        var candidate = session.CaptureSnapshot();
        var s = candidate.Current;
        int card = s.Piles[(int)PileType.Hand][0];
        switch (error)
        {
            case "format": candidate = candidate with { Format = ScenarioDefinition.CurrentFormat }; break;
            case "version": candidate = candidate with { SchemaVersion = 2 }; break;
            case "ruleset": candidate = candidate with { Ruleset = "unknown" }; break;
            case "scenario": candidate = candidate with { Scenario = (ScenarioId)999 }; break;
            case "recipe": candidate = candidate with { Scenario = ScenarioId.Custom }; break;
            case "null-world": candidate = candidate with { Initial = null! }; break;
            case "slot": s.Entities[card].DataIndex = int.MaxValue; break;
            case "cursor": s = s with { Cards = s.Cards.Append(default).ToArray() }; break;
            case "owner": s.Entities[card].OwnerId = s.PlayerId; break;
            case "tombstone": s.Entities[card].Type = EntityType.None; break;
            case "pile": s.Piles[(int)PileType.Draw] = s.Piles[(int)PileType.Draw].Append(card).ToArray(); break;
            case "enemy-index": s = s with { EnemyIds = s.EnemyIds.Reverse().ToArray() }; break;
            case "definition": s.Entities[card].DefinitionId = int.MaxValue; break;
            case "attribute": s.Attributes[card] = [new() { Type = AttributeType.Replay, Value = 1 }, new() { Type = AttributeType.Replay, Value = 2 }]; break;
            case "subscriber": s.Subscribers[(int)EventType.CalculateDamage] = [card, card]; break;
            case "rng": s = s with { DeckRng = new(0, 4) }; break;
            case "pending": s = s with { PendingDecision = s.PendingDecision with { Remaining = 0 } }; break;
            case "effect": s.Effects[0] = s.Effects[0] with { TargetId = int.MaxValue }; break;
            case "event": s.Effects[0] = s.Effects[0] with { Event = new(EventType.Count, 0, 0, 0, 0) }; break;
            case "terminal": s = s with { Outcome = CombatOutcome.Victory }; break;
            case "mid-effect": s = s with { PendingDecision = default }; break;
            default: throw new ArgumentOutOfRangeException(nameof(error));
        }
        if (error != "null-world") candidate = candidate with { Current = s };
        Assert.Throws<InvalidDataException>(() => session.LoadSnapshot(candidate));
        Assert.Equal(before, CombatSnapshotJson.Serialize(session.CaptureSnapshot()));
    }

    [Theory]
    [InlineData("missing-root")]
    [InlineData("missing-slot-field")]
    [InlineData("missing-effect-field")]
    [InlineData("missing-event-field")]
    [InlineData("missing-rng-field")]
    [InlineData("missing-pending-field")]
    [InlineData("missing-player-counter")]
    [InlineData("unknown-member")]
    [InlineData("duplicate-member")]
    [InlineData("numeric-enum")]
    [InlineData("null-row")]
    [InlineData("malformed")]
    [InlineData("oversized")]
    public void StrictJsonRejectsMissingOrAmbiguousLogicalFields(string error)
    {
        string json = CombatSnapshotJson.Serialize(new CombatSession(ScenarioId.DPending, 50).CaptureSnapshot());
        var root = JsonNode.Parse(json)!.AsObject();
        var s = root["current"]!;
        string? direct = null;
        switch (error)
        {
            case "missing-root": root.Remove("initialScenario"); break;
            case "missing-slot-field": s["entities"]![0]!.AsObject().Remove("ownerId"); break;
            case "missing-effect-field": s["effects"]![0]!.AsObject().Remove("secondaryValue"); break;
            case "missing-event-field": s["effects"]![0]!["event"]!.AsObject().Remove("isAttack"); break;
            case "missing-rng-field": s["deckRng"]!.AsObject().Remove("increment"); break;
            case "missing-pending-field": s["pendingDecision"]!.AsObject().Remove("optional"); break;
            case "missing-player-counter": s["player"]!.AsObject().Remove("hpLossEventsThisCombat"); break;
            case "unknown-member": s["player"]!["unrecognized"] = 1; break;
            case "duplicate-member": direct = json.Insert(1, "\"schemaVersion\":1,"); break;
            case "numeric-enum": s["outcome"] = 0; break;
            case "null-row": s["piles"]![0] = null; break;
            case "malformed": direct = "{"; break;
            case "oversized": direct = new string(' ', CombatSnapshotJson.MaxFileBytes + 1); break;
            default: throw new ArgumentOutOfRangeException(nameof(error));
        }
        Assert.Throws<InvalidDataException>(() => CombatSnapshotJson.Deserialize(direct ?? root.ToJsonString()));
    }

    [Fact]
    public void SchemaOneLogicalFieldNamesArePinned()
    {
        var root = JsonNode.Parse(CombatSnapshotJson.Serialize(new CombatSession(ScenarioId.DPending, 50).CaptureSnapshot()))!;
        static void Fields(JsonNode node, params string[] names) =>
            Assert.Equal(names.Order(StringComparer.Ordinal).ToArray(),
                node.AsObject().Select(pair => pair.Key).Order(StringComparer.Ordinal).ToArray());
        var s = root["current"]!;
        Fields(root, "format", "schemaVersion", "ruleset", "scenario", "seed", "initialScenario", "initial", "current");
        Fields(s, "entities", "creatures", "cards", "ownedSlots", "attributes", "piles", "enemyIds",
            "subscribers", "effects", "playerId", "player", "turn", "isPlayerTurn", "outcome",
            "pendingDecision", "deckRng", "enemyRng", "effectRng");
        Fields(s["entities"]![0]!, "type", "dataIndex", "definitionId", "ownerId");
        Fields(s["creatures"]![0]!, "maxHp", "hp", "strength", "block", "vulnerable", "weak");
        Fields(s["cards"]![0]!, "pile", "upgraded");
        Fields(s["player"]!, "energy", "stars", "dexterity", "attacksPlayedThisTurn",
            "cardsExhaustedThisTurn", "cardsExhaustedThisCombat", "hpLossEventsThisTurn", "hpLossEventsThisCombat");
        Fields(s["pendingDecision"]!, "type", "sourceEntityId", "sourcePile", "destinationPile", "remaining", "optional", "upgrade");
        Fields(s["effects"]![0]!, "type", "sourceId", "targetId", "value", "secondaryValue", "event");
        Fields(s["effects"]![0]!["event"]!, "type", "sourceId", "targetId", "cardId", "value", "isAttack");
        Fields(s["deckRng"]!, "state", "increment");
    }

    [Fact]
    public void ScenarioAndCombatFormatsAreNotInterchangeable()
    {
        var session = new CombatSession();
        Assert.Throws<InvalidDataException>(() => CombatSnapshotJson.Deserialize(ScenarioJson.Serialize(session.GetInitialScenario())));
        Assert.Throws<InvalidDataException>(() => ScenarioJson.Deserialize(CombatSnapshotJson.Serialize(session.CaptureSnapshot())));
    }
}
