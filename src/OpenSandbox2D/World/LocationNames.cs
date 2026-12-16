using System.Text.Json;

namespace OpenSandbox2D.World;

/// <summary>Map id → English display name (content/data/locations.json). Pure C#.</summary>
public sealed class LocationNames
{
    private readonly Dictionary<string, string> _names;

    public LocationNames(IReadOnlyDictionary<string, string> names)
    {
        _names = new Dictionary<string, string>(names, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Display name, or a title-cased map id when none is listed.</summary>
    public string For(string mapId)
    {
        if (string.IsNullOrWhiteSpace(mapId))
            return "";
        if (_names.TryGetValue(mapId, out var name))
            return name;
        var words = mapId.Replace("interior_", "").Split('_', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words.Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
    }

    public static LocationNames LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return new LocationNames(new Dictionary<string, string>());
        var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))
                  ?? new Dictionary<string, string>();
        return new LocationNames(map);
    }
}
