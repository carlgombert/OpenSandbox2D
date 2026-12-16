using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSandbox2D.Art;

/// <summary>Editable content/data/tile_kinds.json — terrain characteristics for the map brush.</summary>
public sealed class TileKindDocument
{
    private readonly List<TileKindInfo> _kinds = new();
    private readonly string _path;

    public TileKindDocument(string path, IEnumerable<TileKindInfo> kinds)
    {
        _path = path;
        _kinds.AddRange(kinds);
    }

    public string SourcePath => _path;
    public IReadOnlyList<TileKindInfo> Kinds => _kinds;

    public static TileKindDocument Load(string path)
    {
        var kinds = TileKindInfo.Load(path);
        return new TileKindDocument(path, kinds);
    }

    public int NextFreeId()
    {
        if (_kinds.Count == 0)
            return 1;
        return _kinds.Max(k => k.Id) + 1;
    }

    public bool KeyExists(string key) =>
        _kinds.Any(k => string.Equals(k.Key, key, StringComparison.OrdinalIgnoreCase));

    public TileKindInfo Add(
        string key,
        string palette,
        string nameEn,
        string nameRu,
        bool solid = false,
        int? id = null)
    {
        AssetId.EnsureValid(key, "terrain key");
        if (string.IsNullOrWhiteSpace(palette))
            throw new ArgumentException("palette required");
        if (string.IsNullOrWhiteSpace(nameEn) || string.IsNullOrWhiteSpace(nameRu))
            throw new ArgumentException("name.en and name.ru required");
        if (KeyExists(key))
            throw new InvalidOperationException($"terrain key already exists: {key}");

        var newId = id ?? NextFreeId();
        if (_kinds.Any(k => k.Id == newId))
            throw new InvalidOperationException($"terrain id already exists: {newId}");

        var kind = new TileKindInfo
        {
            Id = newId,
            Key = key,
            Palette = palette.Trim().ToLowerInvariant(),
            NameEn = nameEn.Trim(),
            NameRu = nameRu.Trim(),
            Solid = solid
        };
        _kinds.Add(kind);
        return kind;
    }

    public void Save(string? path = null)
    {
        var outPath = path ?? _path;
        var dto = _kinds.Select(k => new Dto
        {
            Id = k.Id,
            Key = k.Key,
            Palette = k.Palette,
            Solid = k.Solid,
            Name = new NameDto { Ru = k.NameRu, En = k.NameEn }
        }).ToList();

        var json = JsonSerializer.Serialize(dto, new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });
        File.WriteAllText(outPath, json + Environment.NewLine);
    }

    private sealed class Dto
    {
        public int Id { get; set; }
        public string Key { get; set; } = "";
        public string Palette { get; set; } = "";
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Solid { get; set; }
        public NameDto Name { get; set; } = new();
    }

    private sealed class NameDto
    {
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
    }
}
