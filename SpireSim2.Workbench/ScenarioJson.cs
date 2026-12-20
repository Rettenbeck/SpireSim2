using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpireSim2.Workbench;

/// <summary>Strict, versioned scenario recipes. No raw CombatState serialization.</summary>
public static class ScenarioJson
{
    public const int MaxFileBytes = 1_048_576;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        MaxDepth = 32
    };

    public static string Serialize(ScenarioDefinition scenario)
    {
        ScenarioBuilder.Validate(scenario);
        return JsonSerializer.Serialize(scenario, Options);
    }

    public static ScenarioDefinition Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxFileBytes)
            throw new InvalidDataException("Scenario file is too large.");
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
            CheckDuplicateNames(document.RootElement);
            var scenario = document.RootElement.Deserialize<ScenarioDefinition>(Options)
                ?? throw new InvalidDataException("Scenario document is null.");
            ScenarioBuilder.Validate(scenario);
            return scenario;
        }
        catch (JsonException ex) { throw new InvalidDataException($"Invalid scenario JSON: {ex.Message}", ex); }
    }

    private static void CheckDuplicateNames(JsonElement e)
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

    public static ScenarioDefinition LoadFile(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxFileBytes) throw new InvalidDataException("Scenario file is too large.");
        using var reader = new StreamReader(stream);
        return Deserialize(reader.ReadToEnd());
    }

    public static void SaveFile(string path, ScenarioDefinition scenario)
    {
        string json = Serialize(scenario); // Validate before touching existing files.
        string fullPath = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(fullPath)!,
            $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, json);
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
