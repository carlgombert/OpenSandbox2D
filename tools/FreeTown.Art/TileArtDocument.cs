using System.Text.Json;

namespace FreeTown.Art;

public sealed class TileArtDocument
{
    public string Id { get; set; } = "";
    public int Size { get; set; } = 16;
    public CharGrid Grid { get; private set; } = new(16, 16);
    public string? SourcePath { get; set; }

    public static TileArtDocument Load(string path)
    {
        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<Dto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("tile json null");

        if (string.IsNullOrWhiteSpace(dto.Id))
            throw new InvalidDataException("tile id required");
        var size = dto.Size > 0 ? dto.Size : 16;
        var doc = new TileArtDocument
        {
            Id = dto.Id.Trim(),
            Size = size,
            SourcePath = path,
            Grid = new CharGrid(size, size)
        };
        doc.Grid.Chars.Clear();
        foreach (var (ch, name) in CharGrid.CharsFromDto(dto.Chars))
            doc.Grid.Chars[ch] = name;
        if (!doc.Grid.Chars.ContainsKey('.'))
            doc.Grid.Chars['.'] = "";
        if (dto.Pixels is null)
            throw new InvalidDataException("pixels required");
        doc.Grid.LoadPixels(dto.Pixels);
        return doc;
    }

    public static TileArtDocument Create(string id, int size = 16)
    {
        var grid = new CharGrid(size, size);
        grid.Chars['a'] = "moss";
        return new TileArtDocument
        {
            Id = id,
            Size = size,
            Grid = grid
        };
    }

    public void Save(string path)
    {
        var dto = new Dto
        {
            Id = Id,
            Size = Size,
            Chars = CharGrid.CharsToDto(Grid.Chars),
            Pixels = Grid.ToPixelRows()
        };
        File.WriteAllText(path, JsonSerializer.Serialize(dto, CharGrid.JsonWrite) + Environment.NewLine);
        SourcePath = path;
    }

    private sealed class Dto
    {
        public string Id { get; set; } = "";
        public int Size { get; set; } = 16;
        public Dictionary<string, string?>? Chars { get; set; }
        public List<string>? Pixels { get; set; }
    }
}
