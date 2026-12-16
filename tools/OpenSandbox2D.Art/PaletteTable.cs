using System.Text.Json;

namespace OpenSandbox2D.Art;

public sealed class PaletteTable
{
    private readonly Dictionary<string, Rgba> _byName = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> Names { get; private set; } = Array.Empty<string>();

    public static PaletteTable Load(string path)
    {
        var json = File.ReadAllText(path);
        var entries = JsonSerializer.Deserialize<List<EntryDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("palette.json was null.");

        var table = new PaletteTable();
        var names = new List<string>();
        foreach (var e in entries)
        {
            if (string.IsNullOrWhiteSpace(e.Name))
                throw new InvalidDataException("palette entry missing name.");
            var key = e.Name.Trim().ToLowerInvariant();
            table._byName[key] = new Rgba(e.R, e.G, e.B);
            names.Add(key);
        }

        table.Names = names;
        return table;
    }

    public Rgba Named(string name) =>
        _byName.TryGetValue(name, out var c) ? c : new Rgba(32, 40, 72);

    public bool TryNamed(string name, out Rgba color) => _byName.TryGetValue(name, out color);

    /// <summary>Nearest opaque palette name by squared RGB distance. Alpha &lt; 128 → null (transparent).</summary>
    public string? NearestName(byte r, byte g, byte b, byte a = 255) =>
        NearestName(r, g, b, a, Names);

    /// <summary>Nearest opaque palette name among <paramref name="candidates"/>.</summary>
    public string? NearestName(
        byte r, byte g, byte b, byte a, IEnumerable<string> candidates)
    {
        if (a < 128)
            return null;

        string? best = null;
        var bestDist = int.MaxValue;
        foreach (var name in candidates)
        {
            if (!_byName.TryGetValue(name, out var c))
                continue;
            var dr = c.R - r;
            var dg = c.G - g;
            var db = c.B - b;
            var dist = dr * dr + dg * dg + db * db;
            if (dist >= bestDist)
                continue;
            bestDist = dist;
            best = name;
            if (dist == 0)
                break;
        }

        return best;
    }

    private sealed class EntryDto
    {
        public string Name { get; set; } = "";
        public byte R { get; set; }
        public byte G { get; set; }
        public byte B { get; set; }
    }
}
