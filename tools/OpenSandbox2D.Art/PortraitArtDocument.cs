using System.Text.Json;

namespace OpenSandbox2D.Art;

public sealed class PortraitArtDocument
{
    public string Id { get; set; } = "";
    public int Size { get; set; } = 64;
    public CharGrid Grid { get; private set; } = new(64, 64);
    public string? SourcePath { get; set; }

    public static PortraitArtDocument Load(string path)
    {
        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<Dto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("portrait json null");

        var size = dto.Size > 0 ? dto.Size : 64;
        var doc = new PortraitArtDocument
        {
            Id = dto.Id.Trim(),
            Size = size,
            SourcePath = path,
            Grid = new CharGrid(size, size)
        };
        doc.Grid.Chars.Clear();
        foreach (var (ch, name) in CharGrid.CharsFromDto(dto.Chars))
            doc.Grid.Chars[ch] = name;
        if (dto.Pixels is null)
            throw new InvalidDataException("pixels required");
        doc.Grid.LoadPixels(dto.Pixels);
        doc.Grid.NormalizeTransparentDot();
        return doc;
    }

    public static PortraitArtDocument Create(string id, int size = 64)
    {
        var grid = new CharGrid(size, size);
        grid.Chars['s'] = "skin";
        grid.Chars['o'] = "ink";
        return new PortraitArtDocument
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
        public int Size { get; set; } = 64;
        public Dictionary<string, string?>? Chars { get; set; }
        public List<string>? Pixels { get; set; }
    }
}
