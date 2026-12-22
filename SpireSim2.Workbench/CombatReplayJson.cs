using System.Text;
using System.Text.Json;

namespace SpireSim2.Workbench;

/// <summary>Cold-path trusted lab replay transport. A replay is reconstructed and
/// validated by the simulator on a detached session, including its redo suffix.</summary>
public static class CombatReplayJson
{
    public const int MaxFileBytes = CombatSnapshotJson.MaxFileBytes;

    private static void Validate(CombatReplayDocument document)
    {
        var detached = new CombatSession();
        detached.LoadReplay(document);
    }

    private static void CheckSize(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxFileBytes)
            throw new InvalidDataException("Combat replay file is too large.");
    }

    public static string Serialize(CombatReplayDocument document)
    {
        Validate(document);
        string json = JsonSerializer.Serialize(document, CombatSnapshotJson.Options);
        CheckSize(json);
        return json;
    }

    public static CombatReplayDocument Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        CheckSize(json);
        try
        {
            using var parsed = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
            CombatSnapshotJson.CheckDuplicateNames(parsed.RootElement);
            var document = parsed.RootElement.Deserialize<CombatReplayDocument>(CombatSnapshotJson.Options)
                ?? throw new InvalidDataException("Combat replay is null.");
            Validate(document);
            return document;
        }
        catch (JsonException ex) { throw new InvalidDataException($"Invalid combat replay JSON: {ex.Message}", ex); }
    }

    public static CombatReplayDocument LoadFile(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxFileBytes) throw new InvalidDataException("Combat replay file is too large.");
        using var reader = new StreamReader(stream);
        return Deserialize(reader.ReadToEnd());
    }

    public static void SaveFile(string path, CombatReplayDocument document)
    {
        string json = Serialize(document);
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
