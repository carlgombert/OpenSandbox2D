using System.Text.Json;
using System.Text.Json.Serialization;

namespace FreeTown.World;

public static class MapLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static TileMap LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Map not found: {path}", path);

        var json = File.ReadAllText(path);
        return LoadFromJson(json, path);
    }

    public static TileMap LoadFromJson(string json, string? sourceName = null)
    {
        MapDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<MapDto>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid map JSON ({sourceName ?? "memory"}): {ex.Message}", ex);
        }

        if (dto is null)
            throw new InvalidDataException($"Map JSON deserialized to null ({sourceName ?? "memory"}).");

        if (string.IsNullOrWhiteSpace(dto.Id))
            throw new InvalidDataException("Map id is required.");
        if (dto.Width <= 0 || dto.Height <= 0)
            throw new InvalidDataException($"Map {dto.Id}: width/height must be positive.");
        if (dto.TileSize <= 0)
            throw new InvalidDataException($"Map {dto.Id}: tileSize must be positive.");
        if (dto.Tiles is null || dto.Collision is null)
            throw new InvalidDataException($"Map {dto.Id}: tiles and collision are required.");

        var expected = dto.Width * dto.Height;
        if (dto.Tiles.Length != expected)
            throw new InvalidDataException(
                $"Map {dto.Id}: tiles length {dto.Tiles.Length} != {expected}.");
        if (dto.Collision.Length != expected)
            throw new InvalidDataException(
                $"Map {dto.Id}: collision length {dto.Collision.Length} != {expected}.");

        var spawnX = dto.Spawn?.X ?? 1;
        var spawnY = dto.Spawn?.Y ?? 1;
        if (spawnX < 0 || spawnY < 0 || spawnX >= dto.Width || spawnY >= dto.Height)
            throw new InvalidDataException($"Map {dto.Id}: spawn out of bounds.");

        var collision = new bool[expected];
        for (var i = 0; i < expected; i++)
            collision[i] = dto.Collision[i] != 0;

        var doors = new List<Door>();
        if (dto.Doors is not null)
        {
            foreach (var d in dto.Doors)
            {
                if (string.IsNullOrWhiteSpace(d.Target))
                    throw new InvalidDataException($"Map {dto.Id}: door target is required.");
                if (d.X < 0 || d.Y < 0 || d.X >= dto.Width || d.Y >= dto.Height)
                    throw new InvalidDataException(
                        $"Map {dto.Id}: door at ({d.X},{d.Y}) out of bounds.");
                if (collision[d.Y * dto.Width + d.X])
                    throw new InvalidDataException(
                        $"Map {dto.Id}: door at ({d.X},{d.Y}) sits on a solid tile.");

                doors.Add(new Door(d.X, d.Y, d.Target, d.SpawnX, d.SpawnY));
            }
        }

        return new TileMap(
            dto.Id,
            dto.Width,
            dto.Height,
            dto.TileSize,
            dto.Tiles,
            collision,
            spawnX,
            spawnY,
            doors);
    }

    private sealed class MapDto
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
        [JsonPropertyName("x")]
        public int X { get; set; }

        [JsonPropertyName("y")]
        public int Y { get; set; }
    }

    private sealed class DoorDto
    {
        [JsonPropertyName("x")]
        public int X { get; set; }

        [JsonPropertyName("y")]
        public int Y { get; set; }

        public string Target { get; set; } = "";

        [JsonPropertyName("spawnX")]
        public int SpawnX { get; set; }

        [JsonPropertyName("spawnY")]
        public int SpawnY { get; set; }
    }
}
