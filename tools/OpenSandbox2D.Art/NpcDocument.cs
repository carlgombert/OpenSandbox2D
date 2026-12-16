using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Art;

/// <summary>Authoring view of <c>content/data/npcs.json</c> for map-builder move/delete.</summary>
public sealed class NpcDocument
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public NpcDocument(string sourcePath, List<NpcEntry> entries)
    {
        SourcePath = sourcePath;
        Entries = entries;
    }

    public string SourcePath { get; }
    public List<NpcEntry> Entries { get; }

    public static NpcDocument Load(string path)
    {
        if (!File.Exists(path))
            return new NpcDocument(path, new List<NpcEntry>());

        var json = File.ReadAllText(path);
        var list = JsonSerializer.Deserialize<List<NpcEntry>>(json, JsonOptions)
                   ?? new List<NpcEntry>();
        return new NpcDocument(path, list);
    }

    public void Save(string? path = null)
    {
        var target = path ?? SourcePath;
        if (string.IsNullOrWhiteSpace(target))
            throw new InvalidOperationException("NPC document has no source path.");

        var dir = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(Entries, JsonOptions);
        File.WriteAllText(target, json + "\n");
    }

    public IEnumerable<NpcEntry> ForMap(string mapId) =>
        Entries.Where(e => string.Equals(e.Map, mapId, StringComparison.OrdinalIgnoreCase));

    public NpcEntry? FindAtTile(string mapId, int tileX, int tileY) =>
        ForMap(mapId).FirstOrDefault(e => e.X == tileX && e.Y == tileY);

    public NpcEntry? FindNearest(string mapId, int tileX, int tileY, int maxDist = 1)
    {
        NpcEntry? best = null;
        var bestDist = int.MaxValue;
        foreach (var e in ForMap(mapId))
        {
            var d = Math.Abs(e.X - tileX) + Math.Abs(e.Y - tileY);
            if (d > maxDist || d >= bestDist)
                continue;
            bestDist = d;
            best = e;
        }

        return best;
    }

    public bool TryRemove(NpcEntry entry) => Entries.Remove(entry);
}

public sealed class NpcEntry
{
    public string Id { get; set; } = "";
    public NpcName Name { get; set; } = new();
    public string Map { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public string? Dialogue { get; set; }
    public string? Color { get; set; }
    public string? Sprite { get; set; }
    public string? Portrait { get; set; }
    public string? Panic { get; set; }

    [JsonIgnore]
    public bool IsInteractable => !string.IsNullOrWhiteSpace(Dialogue);

    [JsonIgnore]
    public string Display =>
        string.IsNullOrWhiteSpace(Name?.En) ? Id : $"{Name.En} ({Id})";
}

public sealed class NpcName
{
    public string Ru { get; set; } = "";
    public string En { get; set; } = "";
}
