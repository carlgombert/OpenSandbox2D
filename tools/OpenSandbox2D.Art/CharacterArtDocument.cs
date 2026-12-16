using System.Text.Json;

namespace OpenSandbox2D.Art;

public sealed class CharacterArtDocument
{
    public static readonly string[] DefaultDirs = { "south", "east", "west", "north" };

    public string Id { get; set; } = "";
    public int FrameWidth { get; set; } = 16;
    public int FrameHeight { get; set; } = 24;
    public int FrameCount { get; set; } = 4;
    public List<string> Dirs { get; set; } = DefaultDirs.ToList();
    public CharGrid Grid { get; private set; } = new(64, 96);
    public string? SourcePath { get; set; }

    public int SheetWidth => FrameWidth * FrameCount;
    public int SheetHeight => FrameHeight * Dirs.Count;

    public static CharacterArtDocument Load(string path)
    {
        var json = File.ReadAllText(path);
        var dto = JsonSerializer.Deserialize<Dto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("character json null");

        var frameCount = dto.FrameCount > 0 ? dto.FrameCount : 4;
        var dirs = dto.Dirs is { Count: > 0 }
            ? dto.Dirs.Select(d => d.Trim().ToLowerInvariant()).ToList()
            : DefaultDirs.ToList();
        var w = dto.FrameWidth * frameCount;
        var h = dto.FrameHeight * dirs.Count;
        var doc = new CharacterArtDocument
        {
            Id = dto.Id.Trim(),
            FrameWidth = dto.FrameWidth,
            FrameHeight = dto.FrameHeight,
            FrameCount = frameCount,
            Dirs = dirs,
            SourcePath = path,
            Grid = new CharGrid(w, h)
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

    public static CharacterArtDocument Create(
        string id,
        int frameWidth = 16,
        int frameHeight = 24,
        int frameCount = 4,
        IReadOnlyList<string>? dirs = null)
    {
        var dirList = dirs is { Count: > 0 }
            ? dirs.Select(d => d.Trim().ToLowerInvariant()).ToList()
            : DefaultDirs.ToList();
        var w = frameWidth * frameCount;
        var h = frameHeight * dirList.Count;
        var grid = new CharGrid(w, h);
        grid.Chars['o'] = "ink";
        grid.Chars['s'] = "skin";
        return new CharacterArtDocument
        {
            Id = id,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            FrameCount = frameCount,
            Dirs = dirList,
            Grid = grid
        };
    }

    public void Save(string path)
    {
        var dto = new Dto
        {
            Id = Id,
            FrameWidth = FrameWidth,
            FrameHeight = FrameHeight,
            FrameCount = FrameCount,
            Dirs = Dirs,
            Chars = CharGrid.CharsToDto(Grid.Chars),
            Pixels = Grid.ToPixelRows()
        };
        File.WriteAllText(path, JsonSerializer.Serialize(dto, CharGrid.JsonWrite) + Environment.NewLine);
        SourcePath = path;
    }

    private sealed class Dto
    {
        public string Id { get; set; } = "";
        public int FrameWidth { get; set; }
        public int FrameHeight { get; set; }
        public int FrameCount { get; set; }
        public List<string>? Dirs { get; set; }
        public Dictionary<string, string?>? Chars { get; set; }
        public List<string>? Pixels { get; set; }
    }
}
