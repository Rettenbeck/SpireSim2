using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SpireSim2.Core;
using SpireSim2.GameData;

namespace SpireSim2.Workbench;

/// <summary>Cold-path JSON transport for exact logical data. Not a game save,
/// search observation, or replay. No derived fields reconstructed from a seed.</summary>
public static class CombatSnapshotJson
{
    public const int MaxFileBytes = 16 * 1024 * 1024;
    private static readonly SpireSim2.Core.GameData Data = StarterData.Create();

    private static readonly HashSet<Type> StrictValueTypes =
    [
        typeof(Entity), typeof(CreatureState), typeof(CardState), typeof(OwnedState),
        typeof(PlayerState), typeof(SpireSim2.Core.Attribute), typeof(EffectInstance),
        typeof(CombatEvent), typeof(PendingDecision), typeof(RandomStreamSnapshot), typeof(CombatAction)
    ];

    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        IncludeFields = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        MaxDepth = 32,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                info =>
                {
                    if (!StrictValueTypes.Contains(info.Type)) return;
                    foreach (var member in info.Properties)
                    {
                        // Explicitly require every logical scalar, even if zero.
                        member.IsRequired = true;
                        if (info.Type == typeof(RandomStreamSnapshot))
                            member.NumberHandling = JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString;
                    }
                }
            }
        }
    };

    internal static (CombatState Initial, CombatState Current, ScenarioDefinition? Recipe) Restore(
        CombatSnapshotDocument document, SpireSim2.Core.GameData data)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Format != CombatSnapshotDocument.CurrentFormat)
            throw new InvalidDataException("Not a combat snapshot document.");
        if (document.SchemaVersion != CombatSnapshotDocument.CurrentSchemaVersion)
            throw new InvalidDataException("Unsupported combat snapshot schema version.");
        if (document.Ruleset != CombatSnapshotDocument.CurrentRuleset)
            throw new InvalidDataException("Unsupported combat snapshot ruleset. Migration is required.");
        if (!Enum.IsDefined(document.Scenario))
            throw new InvalidDataException("Unknown scenario.");
        if (document.Scenario == ScenarioId.Custom)
        {
            if (document.InitialScenario is null || document.InitialScenario.Seed != document.Seed)
                throw new InvalidDataException("Custom scenario metadata and seed must match.");
            ScenarioBuilder.Validate(document.InitialScenario);
        }
        else if (document.InitialScenario is not null)
            throw new InvalidDataException("Built-in snapshot must not include a custom recipe.");
        if (document.Initial is null || document.Current is null)
            throw new InvalidDataException("Both initial and current combat are required.");

        var initial = CombatState.RestoreSnapshot(document.Initial, data);
        var current = CombatState.RestoreSnapshot(document.Current, data);
        var simulator = new CombatSimulator(data);
        ValidateBoundary(initial, simulator);
        ValidateBoundary(current, simulator);
        return (initial, current, document.InitialScenario?.DetachedCopy());
    }

    private static void ValidateBoundary(CombatState state, CombatSimulator simulator)
    {
        // The Core API can also checkpoint between ResolveNext calls. The manual
        // client can only resume at a legal decision or terminal state.
        if (state.Outcome == CombatOutcome.Ongoing &&
            (state.PendingDecision.Type == DecisionType.None && (state.EffectCount != 0 || !state.IsPlayerTurn) ||
             simulator.GetLegalActions(state, Span<CombatAction>.Empty) == 0))
            throw new InvalidDataException("Workbench snapshots must be at a legal decision or terminal state.");
        if (state.GetEntity(state.PlayerId).DefinitionId != 0)
            throw new InvalidDataException("Unsupported player definition in this ruleset.");
    }

    public static string Serialize(CombatSnapshotDocument document)
    {
        _ = Restore(document, Data);
        string json = JsonSerializer.Serialize(document, Options);
        CheckSize(json);
        return json;
    }

    public static CombatSnapshotDocument Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        CheckSize(json);
        try
        {
            using var parsed = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
            CheckDuplicateNames(parsed.RootElement);
            var document = parsed.RootElement.Deserialize<CombatSnapshotDocument>(Options)
                ?? throw new InvalidDataException("Combat snapshot is null.");
            _ = Restore(document, Data);
            return document;
        }
        catch (JsonException ex) { throw new InvalidDataException($"Invalid combat snapshot JSON: {ex.Message}", ex); }
    }

    private static void CheckSize(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxFileBytes)
            throw new InvalidDataException("Combat snapshot file is too large.");
    }

    internal static void CheckDuplicateNames(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in e.EnumerateObject())
            {
                if (!names.Add(property.Name)) throw new InvalidDataException($"Duplicate JSON property: {property.Name}.");
                CheckDuplicateNames(property.Value);
            }
        }
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (var child in e.EnumerateArray()) CheckDuplicateNames(child);
    }

    public static CombatSnapshotDocument LoadFile(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxFileBytes) throw new InvalidDataException("Combat snapshot file is too large.");
        using var reader = new StreamReader(stream);
        return Deserialize(reader.ReadToEnd());
    }

    public static void SaveFile(string path, CombatSnapshotDocument document)
    {
        string json = Serialize(document); // Never touch an existing save until validated.
        string fullPath = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(fullPath)!,
            $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, json);
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
