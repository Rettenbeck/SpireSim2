using System.Text.Json.Nodes;
using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Workbench;
using Xunit;

public class ScenarioEditorTests
{
    private static CombatSimulator Simulator() => new(StarterData.Create());

    private static ScenarioDefinition Example(bool shuffle = false) => new()
    {
        Name = "Power test / Ä",
        Seed = ulong.MaxValue,
        ShuffleDeck = shuffle,
        Player = new(80, 54, Strength: 2, Dexterity: -1, Weak: 1, Vulnerable: 2, Stars: 3),
        Enemies = [new(40, 32, Strength: 2, Block: 5, Weak: 2, Vulnerable: 1), new(30, 30)],
        Deck = [new(CardId.Strike), new(CardId.Defend), new(CardId.Bash, true),
            new(CardId.PommelStrike), new(CardId.ShrugItOff), new(CardId.Strike, true), new(CardId.Defend, true)],
        StartingBuffs = [new(BuffId.DemonForm, 2), new(BuffId.Pyre, 2)]
    };

    [Theory]
    [InlineData(ScenarioId.Starter)]
    [InlineData(ScenarioId.A)]
    [InlineData(ScenarioId.B)]
    [InlineData(ScenarioId.C)]
    [InlineData(ScenarioId.D)]
    public void EditablePresetsMatchValidatedOriginals(ScenarioId fixture)
    {
        var sim = Simulator();
        var original = ScenarioCatalog.CreateStarted(sim, fixture, 50);
        var recipe = ScenarioCatalog.CreateEditable(fixture, 50);
        var decoded = ScenarioJson.Deserialize(ScenarioJson.Serialize(recipe));
        var rebuilt = ScenarioBuilder.CreateStarted(sim, decoded);
        CombatStateAudit.Equal(original, rebuilt);
        CombatStateAudit.Validate(sim, rebuilt);
    }

    [Fact]
    public void CatalogCoversAllIroncladDefinitionsAndLabEntries()
    {
        var data = StarterData.Create();
        var ids = ScenarioBuilder.AllowedCards;
        Assert.Equal(87, ids.Count); // 85 singleplayer cards + GiantRock + test status
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Contains(CardId.Break, ids);
        Assert.Contains(CardId.Corruption, ids);
        Assert.Contains(CardId.GiantRock, ids);
        Assert.Contains(CardId.UnplayableStatus, ids);
        Assert.DoesNotContain(CardId.Hologram, ids);
        Assert.DoesNotContain(CardId.Venerate, ids);
        foreach (var id in ids)
        {
            Assert.Equal(id, data.Card((int)id, false).Id);
            Assert.Equal(id, data.Card((int)id, true).Id);
        }
    }

    [Fact]
    public void OrderedDeckPreservesCopiesUpgradesAndCreatureSetup()
    {
        var sim = Simulator();
        var s = ScenarioBuilder.CreateStarted(sim, Example());
        Assert.Equal(1, s.Turn);
        var player = s.Creature(s.PlayerId);
        Assert.Equal(80, player.MaxHp);
        Assert.Equal(54, player.Hp);
        Assert.Equal(4, player.Strength); // base + pre-existing Demon Form at turn start
        Assert.Equal(-1, s.Player.Dexterity);
        Assert.Equal(1, player.Weak);
        Assert.Equal(2, player.Vulnerable);
        Assert.Equal(3, s.Player.Stars);
        Assert.Equal(5, s.Player.Energy); // normal reset + Pyre reaction
        var enemy = s.Creature(s.EnemyIds[0]);
        Assert.Equal(40, enemy.MaxHp);
        Assert.Equal(32, enemy.Hp);
        Assert.Equal(2, enemy.Strength);
        Assert.Equal(5, enemy.Block);
        Assert.Equal(2, enemy.Weak);
        Assert.Equal(1, enemy.Vulnerable);
        Assert.Equal(30, s.Creature(s.EnemyIds[1]).Hp);
        Assert.Equal(new[]
        {
            new ScenarioCard(CardId.Defend, true), new ScenarioCard(CardId.Strike, true),
            new ScenarioCard(CardId.ShrugItOff), new ScenarioCard(CardId.PommelStrike),
            new ScenarioCard(CardId.Bash, true)
        }, s.Pile(PileType.Hand).ToArray().Select(id =>
            new ScenarioCard((CardId)s.GetEntity(id).DefinitionId, s.Card(id).Upgraded)).ToArray());
        Assert.Equal(new[] { CardId.Strike, CardId.Defend }, s.Pile(PileType.Draw).ToArray().Select(id =>
            (CardId)s.GetEntity(id).DefinitionId).ToArray());
        CombatStateAudit.Validate(sim, s);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void JsonRoundTripPreservesRecipeAndDeterministicContinuation(bool shuffle)
    {
        var input = Example(shuffle);
        string json = ScenarioJson.Serialize(input);
        Assert.Contains("\"seed\": \"18446744073709551615\"", json);
        Assert.Contains("\"cardId\": \"Bash\"", json);
        var decoded = ScenarioJson.Deserialize(json);
        Assert.Equal(input.Seed, decoded.Seed);
        Assert.Equal(input.Name, decoded.Name);
        Assert.Equal(input.Player, decoded.Player);
        Assert.Equal(input.Enemies, decoded.Enemies);
        Assert.Equal(input.Deck, decoded.Deck);
        Assert.Equal(input.StartingBuffs, decoded.StartingBuffs);
        Assert.Equal(input.ShuffleDeck, decoded.ShuffleDeck);
        Assert.Equal(json, ScenarioJson.Serialize(decoded));

        var sim = Simulator();
        var a = ScenarioBuilder.CreateStarted(sim, input);
        var b = ScenarioBuilder.CreateStarted(sim, decoded);
        CombatStateAudit.Equal(a, b);
        for (int i = 0; i < 20 && a.Outcome == CombatOutcome.Ongoing; i++)
        {
            var legal = CombatStateAudit.Actions(sim, a);
            Assert.NotEmpty(legal);
            var action = legal[i % legal.Length];
            sim.ApplyAction(a, action);
            sim.ApplyAction(b, action);
            CombatStateAudit.Equal(a, b);
        }
    }

    [Fact]
    public void OpeningOverridesAreOneTimeAfterStartEffects()
    {
        var recipe = ScenarioCatalog.CreateEditable(ScenarioId.Starter, 1) with
        {
            Player = new(80, 80, OpeningEnergy: 1, OpeningBlock: 12),
            StartingBuffs = [new(BuffId.Pyre, 2)]
        };
        var session = new CombatSession();
        session.Load(recipe);
        var initial = session.GetView();
        Assert.Equal(1, initial.Player.Energy);
        Assert.Equal(12, initial.Player.Block);
        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        var next = session.GetView();
        Assert.Equal(5, next.Player.Energy);
        Assert.Equal(0, next.Player.Block);
        session.Reset();
        Assert.Equal(1, session.GetView().Player.Energy);
        Assert.Equal(12, session.GetView().Player.Block);
    }

    [Fact]
    public void OpeningOverrideRejectsTerminalOpeningWithoutChangingSession()
    {
        var scenario = Example() with
        {
            Player = new(80, 80), Enemies = [new(1, 1)],
            Deck = [new(CardId.Strike)], StartingBuffs = [new(BuffId.Hellraiser, 1)]
        };
        Assert.Equal(CombatOutcome.Victory, ScenarioBuilder.CreateStarted(Simulator(), scenario).Outcome);
        var session = new CombatSession(ScenarioId.DPending, 50);
        var before = session.CloneState();
        Assert.Throws<InvalidDataException>(() =>
            session.Load(scenario with { Player = scenario.Player with { OpeningEnergy = 1 } }));
        Assert.Equal(ScenarioId.DPending, session.Scenario);
        CombatStateAudit.Equal(before, session.CloneState());
    }

    [Fact]
    public void SessionOwnsRecipeAndExportsInitialNotLiveCombat()
    {
        var scenario = Example();
        var session = new CombatSession();
        session.Load(scenario);
        string saved = ScenarioJson.Serialize(session.GetInitialScenario());
        var root = session.CloneState();
        Assert.Equal(ScenarioId.Custom, session.Scenario);
        Assert.Equal(scenario.Name, session.ScenarioName);
        scenario.Deck[0] = new(CardId.Corruption);
        scenario.Enemies[0] = new(1, 1);
        scenario.StartingBuffs[0] = new(BuffId.Colossus, 1);
        var exported = session.GetInitialScenario();
        exported.Deck[0] = new(CardId.Break);
        Assert.Equal(saved, ScenarioJson.Serialize(session.GetInitialScenario()));

        Assert.True(session.TryApply(new(ActionType.EndTurn)));
        Assert.Equal(2, session.GetView().Turn);
        Assert.Equal(saved, ScenarioJson.Serialize(session.GetInitialScenario()));
        var current = session.CloneState();
        Assert.Throws<InvalidDataException>(() => session.Load(exported with { Deck = [] }));
        CombatStateAudit.Equal(current, session.CloneState());
        Assert.Equal(saved, ScenarioJson.Serialize(session.GetInitialScenario()));
        session.Reset();
        CombatStateAudit.Equal(root, session.CloneState());
        session.Load(ScenarioId.A, 17);
        Assert.Equal(ScenarioId.A, session.Scenario);
        Assert.Equal("A", session.GetInitialScenario().Name);
        Assert.Equal(17UL, session.GetInitialScenario().Seed);
    }

    [Fact]
    public void PendingFixtureCannotBeMislabeledInitialRecipe()
    {
        var session = new CombatSession(ScenarioId.DPending, 50);
        var before = session.CloneState();
        Assert.False(session.CanExportScenario);
        Assert.Throws<InvalidOperationException>(() => session.GetInitialScenario());
        Assert.Throws<ArgumentOutOfRangeException>(() => ScenarioCatalog.CreateEditable(ScenarioId.DPending, 50));
        CombatStateAudit.Equal(before, session.CloneState());
    }

    [Fact]
    public void FileSaveLoadOverwriteAndInvalidSavePreserveValidFile()
    {
        string dir = Path.Combine(Path.GetTempPath(), "SpireSim2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "test.scenario.json");
        try
        {
            var initial = Example();
            ScenarioJson.SaveFile(path, initial);
            Assert.Equal(ScenarioJson.Serialize(initial), File.ReadAllText(path));
            var modified = initial with { Name = "Updated", Seed = 0 };
            ScenarioJson.SaveFile(path, modified);
            Assert.Equal(ScenarioJson.Serialize(modified), ScenarioJson.Serialize(ScenarioJson.LoadFile(path)));
            Assert.Throws<InvalidDataException>(() => ScenarioJson.SaveFile(path, modified with { Deck = [] }));
            Assert.Equal(ScenarioJson.Serialize(modified), File.ReadAllText(path));
            Assert.Single(Directory.GetFiles(dir));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Theory]
    [InlineData("format")]
    [InlineData("version")]
    [InlineData("ruleset")]
    [InlineData("name")]
    [InlineData("player-hp")]
    [InlineData("player-modifier")]
    [InlineData("resource")]
    [InlineData("no-enemies")]
    [InlineData("too-many-enemies")]
    [InlineData("enemy-id")]
    [InlineData("enemy-hp")]
    [InlineData("no-deck")]
    [InlineData("large-deck")]
    [InlineData("unsupported-card")]
    [InlineData("unknown-card")]
    [InlineData("null-card")]
    [InlineData("duplicate-buff")]
    [InlineData("bad-buff")]
    [InlineData("unique-buff")]
    [InlineData("null-buffs")]
    public void InvalidRecipesAreRejectedBeforeConstruction(string error)
    {
        var valid = Example();
        var invalid = error switch
        {
            "format" => valid with { Format = "SpireSim2.snapshot" },
            "version" => valid with { SchemaVersion = 2 },
            "ruleset" => valid with { Ruleset = "unknown" },
            "name" => valid with { Name = "  " },
            "player-hp" => valid with { Player = valid.Player with { Hp = 81 } },
            "player-modifier" => valid with { Player = valid.Player with { Dexterity = -1001 } },
            "resource" => valid with { Player = valid.Player with { OpeningEnergy = -1 } },
            "no-enemies" => valid with { Enemies = [] },
            "too-many-enemies" => valid with { Enemies = Enumerable.Repeat(new ScenarioEnemy(1, 1), 17).ToArray() },
            "enemy-id" => valid with { Enemies = [new(10, 10, DefinitionId: 99)] },
            "enemy-hp" => valid with { Enemies = [new(10, 0)] },
            "no-deck" => valid with { Deck = [] },
            "large-deck" => valid with { Deck = Enumerable.Repeat(new ScenarioCard(CardId.Strike), 501).ToArray() },
            "unsupported-card" => valid with { Deck = [new(CardId.Hologram)] },
            "unknown-card" => valid with { Deck = [new((CardId)9999)] },
            "null-card" => valid with { Deck = [null!] },
            "duplicate-buff" => valid with { StartingBuffs = [new(BuffId.Pyre, 1), new(BuffId.Pyre, 2)] },
            "bad-buff" => valid with { StartingBuffs = [new((BuffId)999, 1)] },
            "unique-buff" => valid with { StartingBuffs = [new(BuffId.Barricade, 2)] },
            "null-buffs" => valid with { StartingBuffs = null! },
            _ => throw new ArgumentOutOfRangeException(nameof(error))
        };
        Assert.Throws<InvalidDataException>(() => ScenarioBuilder.Validate(invalid));
        Assert.Throws<InvalidDataException>(() => ScenarioBuilder.CreateStarted(Simulator(), invalid));
    }

    [Theory]
    [InlineData("missing-version")]
    [InlineData("missing-deck")]
    [InlineData("unknown-member")]
    [InlineData("numeric-card")]
    [InlineData("unknown-card")]
    [InlineData("duplicate-member")]
    [InlineData("malformed")]
    [InlineData("null")]
    [InlineData("oversized")]
    public void StrictJsonRejectsAmbiguousOrUnsupportedInput(string error)
    {
        string valid = ScenarioJson.Serialize(Example());
        var root = JsonNode.Parse(valid)!.AsObject();
        string bad;
        switch (error)
        {
            case "missing-version": root.Remove("schemaVersion"); bad = root.ToJsonString(); break;
            case "missing-deck": root.Remove("deck"); bad = root.ToJsonString(); break;
            case "unknown-member": root["unexpected"] = true; bad = root.ToJsonString(); break;
            case "numeric-card": root["deck"]![0]!["cardId"] = 1; bad = root.ToJsonString(); break;
            case "unknown-card": root["deck"]![0]!["cardId"] = "NotACard"; bad = root.ToJsonString(); break;
            case "duplicate-member": bad = valid.Insert(1, "\"schemaVersion\":1,"); break;
            case "malformed": bad = "{"; break;
            case "null": bad = "null"; break;
            case "oversized": bad = new string(' ', ScenarioJson.MaxFileBytes + 1); break;
            default: throw new ArgumentOutOfRangeException(nameof(error));
        }
        Assert.Throws<InvalidDataException>(() => ScenarioJson.Deserialize(bad));
    }
}
