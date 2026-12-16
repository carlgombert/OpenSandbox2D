using System.Text.Json;

namespace OpenSandbox2D.Art;

/// <summary>Editable content/tiles/singles.json — non-autotiled terrain → tile id map.</summary>
public sealed class SinglesDocument
{
    private readonly Dictionary<int, string> _entries = new();
    private readonly string _path;

    public SinglesDocument(string path, IDictionary<int, string> entries)
    {
        _path = path;
        foreach (var (id, tile) in entries)
            _entries[id] = tile;
    }

    public IReadOnlyDictionary<int, string> Entries => _entries;

    public static SinglesDocument Load(string path)
    {
        if (!File.Exists(path))
            return new SinglesDocument(path, new Dictionary<int, string>());

        var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                  ?? new Dictionary<string, string>();

        var map = new Dictionary<int, string>();
        foreach (var (key, value) in raw)
        {
            if (!int.TryParse(key, out var id))
                continue;
            if (!string.IsNullOrWhiteSpace(value))
                map[id] = value.Trim();
        }

        return new SinglesDocument(path, map);
    }

    public void Set(int terrainId, string tileId)
    {
        AssetId.EnsureValid(tileId, "tile id");
        _entries[terrainId] = tileId;
    }

    public void Save(string? path = null)
    {
        var outPath = path ?? _path;
        var ordered = _entries
            .OrderBy(kv => kv.Key)
            .ToDictionary(kv => kv.Key.ToString(), kv => kv.Value);
        var json = JsonSerializer.Serialize(ordered, new JsonSerializerOptions { WriteIndented = true });
        var dir = Path.GetDirectoryName(outPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(outPath, json + Environment.NewLine);
    }
}
