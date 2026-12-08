using System.Text.Json;
using System.Text.Json.Serialization;

namespace FreeTown.Art;

public sealed class MapDocument
{
    public string Id { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public int TileSize { get; set; } = 16;
    public int[] Tiles { get; set; } = Array.Empty<int>();
    public int[] Collision { get; set; } = Array.Empty<int>();
    public int SpawnX { get; set; }
    public int SpawnY { get; set; }
    public List<MapDoor> Doors { get; set; } = new();
    public string? SourcePath { get; set; }

    public int GetTile(int x, int y) => Tiles[y * Width + x];

    public void SetTile(int x, int y, int id)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return;
        Tiles[y * Width + x] = id;
    }

    public bool GetSolid(int x, int y) => Collision[y * Width + x] != 0;

    public void SetSolid(int x, int y, bool solid)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return;
        Collision[y * Width + x] = solid ? 1 : 0;
    }

    public static MapDocument Load(string path)
    {
        var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("map null");

        var expected = dto.Width * dto.Height;
        if (dto.Tiles is null || dto.Collision is null || dto.Tiles.Length != expected)
            throw new InvalidDataException("map tiles/collision invalid");

        return new MapDocument
        {
            Id = dto.Id,
            Width = dto.Width,
            Height = dto.Height,
            TileSize = dto.TileSize > 0 ? dto.TileSize : 16,
            Tiles = (int[])dto.Tiles.Clone(),
            Collision = (int[])dto.Collision.Clone(),
            SpawnX = dto.Spawn?.X ?? 1,
            SpawnY = dto.Spawn?.Y ?? 1,
            Doors = dto.Doors?.Select(d => new MapDoor(d.X, d.Y, d.Target, d.SpawnX, d.SpawnY)).ToList()
                    ?? new List<MapDoor>(),
            SourcePath = path
        };
    }

    public void Save(string path)
    {
        var dto = new Dto
        {
            Id = Id,
            Width = Width,
            Height = Height,
            TileSize = TileSize,
            Tiles = Tiles,
            Collision = Collision,
            Spawn = new SpawnDto { X = SpawnX, Y = SpawnY },
            Doors = Doors.Select(d => new DoorDto
            {
                X = d.X,
                Y = d.Y,
                Target = d.Target,
                SpawnX = d.SpawnX,
                SpawnY = d.SpawnY
            }).ToList()
        };
        File.WriteAllText(path, JsonSerializer.Serialize(dto, new JsonSerializerOptions
        {
            WriteIndented = false
        }) + Environment.NewLine);
        SourcePath = path;
    }

    private sealed class Dto
    {
        public string Id { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public int TileSize { get; set; } = 16;
        public int[]? Tiles { get; set; }
        public int[]? Collision { get; set; }
        public SpawnDto? Spawn { get; set; }
        public List<DoorDto>? Doors { get; set; }
    }

    private sealed class SpawnDto
    {
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("y")] public int Y { get; set; }
    }

    private sealed class DoorDto
    {
        [JsonPropertyName("x")] public int X { get; set; }
        [JsonPropertyName("y")] public int Y { get; set; }
        public string Target { get; set; } = "";
        public int SpawnX { get; set; }
        public int SpawnY { get; set; }
    }
}

public sealed record MapDoor(int X, int Y, string Target, int SpawnX, int SpawnY);

public sealed class TileKindInfo
{
    public int Id { get; init; }
    public string Key { get; init; } = "";
    public string Palette { get; init; } = "";
    public string NameEn { get; init; } = "";
    public string NameRu { get; init; } = "";
    public string Display => $"{Id} · {NameEn}";

    public static List<TileKindInfo> Load(string path)
    {
        var list = JsonSerializer.Deserialize<List<Dto>>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new();
        return list.Select(d => new TileKindInfo
        {
            Id = d.Id,
            Key = d.Key ?? "",
            Palette = d.Palette ?? "",
            NameEn = d.Name?.En ?? d.Key ?? "",
            NameRu = d.Name?.Ru ?? ""
        }).ToList();
    }

    private sealed class Dto
    {
        public int Id { get; set; }
        public string? Key { get; set; }
        public string? Palette { get; set; }
        public NameDto? Name { get; set; }
    }

    private sealed class NameDto
    {
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
    }
}
