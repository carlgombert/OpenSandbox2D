using System.Text.Json;
using System.Text.Json.Serialization;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.World;

public static class MapLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static TileMap LoadFromFile(
        string path,
        IReadOnlyDictionary<string, PropDef>? props = null)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Map not found: {path}", path);

        var json = File.ReadAllText(path);
        return LoadFromJson(json, path, props);
    }

    public static TileMap LoadFromJson(
        string json,
        string? sourceName = null,
        IReadOnlyDictionary<string, PropDef>? props = null)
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
            const int doorTileId = 7;
            var seen = new HashSet<(int x, int y)>();
            foreach (var d in dto.Doors)
            {
                if (string.IsNullOrWhiteSpace(d.Target))
                    throw new InvalidDataException($"Map {dto.Id}: door target is required.");
                if (d.X < 0 || d.Y < 0 || d.X >= dto.Width || d.Y >= dto.Height)
                    throw new InvalidDataException(
                        $"Map {dto.Id}: door at ({d.X},{d.Y}) out of bounds.");
                if (dto.Tiles[d.Y * dto.Width + d.X] != doorTileId)
                    throw new InvalidDataException(
                        $"Map {dto.Id}: door at ({d.X},{d.Y}) must sit on a door tile.");

                var y = d.Y;
                while (y > 0 && dto.Tiles[(y - 1) * dto.Width + d.X] == doorTileId)
                    y--;
                while (y < dto.Height && dto.Tiles[y * dto.Width + d.X] == doorTileId)
                {
                    collision[y * dto.Width + d.X] = true;
                    var key = (d.X, y);
                    if (seen.Add(key))
                        doors.Add(new Door(d.X, y, d.Target, d.SpawnX, d.SpawnY));
                    y++;
                }
            }
        }

        var objects = new List<MapProp>();
        var solidBoxes = new List<WorldSolidBox>();
        if (dto.Objects is not null)
        {
            foreach (var o in dto.Objects)
            {
                if (string.IsNullOrWhiteSpace(o.Prop))
                    throw new InvalidDataException($"Map {dto.Id}: object prop id is required.");
                var propId = o.Prop.Trim();
                objects.Add(new MapProp(
                    propId,
                    o.X,
                    o.Y,
                    o.Solid,
                    rotation: 0,
                    readable: o.Readable,
                    textRu: o.Text?.Ru ?? "",
                    textEn: o.Text?.En ?? "")
                {
                    Flat = o.Flat,
                    Use = string.IsNullOrWhiteSpace(o.Use) ? null : o.Use.Trim()
                });

                if (!o.Solid)
                    continue;

                solidBoxes.Add(SolidBoxFor(propId, o.X, o.Y, props));
            }
        }

        var warps = ParseWarps(dto.Id, dto.Width, dto.Height, dto.Warps);
        var backdrop = ParseBackdrop(dto.Id, dto.Height, dto.Backdrop);
        var lighting = ParseLighting(dto.Id, dto.Lighting);
        var lights = ParseLights(dto.Lights);
        var facadeDecor = ParseFacadeDecor(dto.Id, dto.Width, dto.Height, dto.FacadeDecor);

        return new TileMap(
            dto.Id,
            dto.Width,
            dto.Height,
            dto.TileSize,
            dto.Tiles,
            collision,
            spawnX,
            spawnY,
            doors,
            objects,
            lighting,
            lights,
            facadeDecor,
            solidBoxes,
            warps,
            backdrop);
    }

    private static List<MapWarp> ParseWarps(string mapId, int width, int height, List<WarpDto>? list)
    {
        var result = new List<MapWarp>();
        if (list is null)
            return result;

        foreach (var w in list)
        {
            if (string.IsNullOrWhiteSpace(w.Target))
                throw new InvalidDataException($"Map {mapId}: warp target is required.");
            var ww = Math.Max(1, w.W);
            var wh = Math.Max(1, w.H);
            if (w.X < 0 || w.Y < 0 || w.X + ww > width || w.Y + wh > height)
                throw new InvalidDataException($"Map {mapId}: warp at ({w.X},{w.Y}) {ww}x{wh} out of bounds.");
            result.Add(new MapWarp(w.X, w.Y, ww, wh, w.Target.Trim(), w.SpawnX, w.SpawnY));
        }

        return result;
    }

    private static MapBackdrop? ParseBackdrop(string mapId, int height, BackdropDto? dto)
    {
        if (dto is null)
            return null;
        if (string.IsNullOrWhiteSpace(dto.Id))
            throw new InvalidDataException($"Map {mapId}: backdrop id is required.");
        if (dto.Horizon < 1 || dto.Horizon >= height)
            throw new InvalidDataException($"Map {mapId}: backdrop horizon {dto.Horizon} must be inside the map.");
        return new MapBackdrop(dto.Id.Trim(), dto.Horizon);
    }

    private static List<FacadeDecor> ParseFacadeDecor(
        string mapId,
        int width,
        int height,
        List<FacadeDecorDto>? list)
    {
        var result = new List<FacadeDecor>();
        if (list is null)
            return result;

        foreach (var d in list)
        {
            if (string.IsNullOrWhiteSpace(d.Id))
                throw new InvalidDataException($"Map {mapId}: facadeDecor id is required.");
            if (d.X < 0 || d.Y < 0 || d.X >= width || d.Y >= height)
                throw new InvalidDataException(
                    $"Map {mapId}: facadeDecor at ({d.X},{d.Y}) out of bounds.");
            result.Add(new FacadeDecor(d.X, d.Y, d.Id.Trim()));
        }

        return result;
    }

    private static MapLightingSettings ParseLighting(string mapId, LightingDto? dto)
    {
        if (dto is null)
            return MapLightingSettings.DefaultForMapId(mapId);

        var mode = MapLightingSettings.DefaultForMapId(mapId).Mode;
        if (!string.IsNullOrWhiteSpace(dto.Mode))
        {
            mode = dto.Mode.Trim().ToLowerInvariant() switch
            {
                "outdoor" => MapLightingMode.Outdoor,
                "indoor" => MapLightingMode.Indoor,
                _ => throw new InvalidDataException($"Map {mapId}: unknown lighting mode '{dto.Mode}'.")
            };
        }

        float? ar = null, ag = null, ab = null;
        if (dto.Ambient is { Length: >= 3 })
        {
            ar = dto.Ambient[0];
            ag = dto.Ambient[1];
            ab = dto.Ambient[2];
        }

        return new MapLightingSettings(mode, ar, ag, ab, dto.Intensity);
    }

    private static List<LightDef> ParseLights(List<LightDto>? list)
    {
        var result = new List<LightDef>();
        if (list is null)
            return result;

        foreach (var l in list)
        {
            float cr = 1f, cg = 0.85f, cb = 0.55f;
            if (l.Color is { Length: >= 3 })
            {
                cr = l.Color[0];
                cg = l.Color[1];
                cb = l.Color[2];
            }

            LightFlicker? flicker = null;
            if (l.Flicker is not null)
                flicker = new LightFlicker { Amp = l.Flicker.Amp, Speed = l.Flicker.Speed };

            result.Add(new LightDef(
                l.X,
                l.Y,
                l.Radius <= 0 ? 48f : l.Radius,
                cr,
                cg,
                cb,
                l.Intensity <= 0 ? 1f : l.Intensity,
                flicker,
                l.NightOnly));
        }

        return result;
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
        public List<ObjectDto>? Objects { get; set; }
        public List<FacadeDecorDto>? FacadeDecor { get; set; }
        public LightingDto? Lighting { get; set; }
        public List<LightDto>? Lights { get; set; }
        public List<WarpDto>? Warps { get; set; }
        public BackdropDto? Backdrop { get; set; }
    }

    private sealed class WarpDto
    {
        [JsonPropertyName("x")]
        public int X { get; set; }

        [JsonPropertyName("y")]
        public int Y { get; set; }

        [JsonPropertyName("w")]
        public int W { get; set; } = 1;

        [JsonPropertyName("h")]
        public int H { get; set; } = 1;

        public string Target { get; set; } = "";

        [JsonPropertyName("spawnX")]
        public int SpawnX { get; set; }

        [JsonPropertyName("spawnY")]
        public int SpawnY { get; set; }
    }

    private sealed class BackdropDto
    {
        public string Id { get; set; } = "";

        /// <summary>First ground row; rows above it are sky.</summary>
        public int Horizon { get; set; }
    }

    private sealed class FacadeDecorDto
    {
        [JsonPropertyName("x")]
        public int X { get; set; }

        [JsonPropertyName("y")]
        public int Y { get; set; }

        public string Id { get; set; } = "";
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

    private sealed class ObjectDto
    {
        public string Prop { get; set; } = "";

        [JsonPropertyName("x")]
        public float X { get; set; }

        [JsonPropertyName("y")]
        public float Y { get; set; }

        public bool Solid { get; set; }

        public bool Readable { get; set; }

        /// <summary>Lies on the ground (road markings, manholes): drawn under actors, never Y-sorted.</summary>
        public bool Flat { get; set; }

        /// <summary>Optional built-in interaction for static map props (e.g. "sleep").</summary>
        public string? Use { get; set; }

        public BilingualTextDto? Text { get; set; }
    }

    private sealed class BilingualTextDto
    {
        public string Ru { get; set; } = "";
        public string En { get; set; } = "";
    }

    private sealed class LightingDto
    {
        public string? Mode { get; set; }
        public float[]? Ambient { get; set; }
        public float? Intensity { get; set; }
    }

    private sealed class LightDto
    {
        [JsonPropertyName("x")]
        public float X { get; set; }

        [JsonPropertyName("y")]
        public float Y { get; set; }

        public float Radius { get; set; }
        public float[]? Color { get; set; }
        public float Intensity { get; set; }
        public FlickerDto? Flicker { get; set; }
        public bool NightOnly { get; set; }
    }

    private sealed class FlickerDto
    {
        public float Amp { get; set; }
        public float Speed { get; set; }
    }

    /// <summary>The world solid box of prop <paramref name="propId"/> standing at (x, y) (feet, world pixels).</summary>
    public static WorldSolidBox SolidBoxFor(string propId, float x, float y, IReadOnlyDictionary<string, PropDef>? props)
    {
        if (props is not null && props.TryGetValue(propId, out var def))
        {
            var hb = def.EffectiveHitbox;
            hb.ToWorld(x, y, def.AnchorX, def.AnchorY, out var bx, out var by);
            return new WorldSolidBox(bx, by, hb.W, hb.H);
        }

        // Unknown prop art: small default at feet.
        var fallback = PropHitbox.DefaultFor(16, 16, 8, 16);
        fallback.ToWorld(x, y, 8, 16, out var fx, out var fy);
        return new WorldSolidBox(fx, fy, fallback.W, fallback.H);
    }
}
