using System.Text.Json;

namespace FreeTown.Art;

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

    private sealed class EntryDto
    {
        public string Name { get; set; } = "";
        public byte R { get; set; }
        public byte G { get; set; }
        public byte B { get; set; }
    }
}
