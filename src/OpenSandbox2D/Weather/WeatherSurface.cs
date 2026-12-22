namespace OpenSandbox2D.Weather;

/// <summary>How a ground tile takes the weather.</summary>
public enum WeatherSurface : byte
{
    /// <summary>Covered or not ground (buildings, walls): no wet pass, no splashes.</summary>
    None,
    /// <summary>Paving, stone, asphalt, boards: dark sheen, glints, clear puddles.</summary>
    Hard,
    /// <summary>Earth, gravel, sand: darkens, muddy puddles.</summary>
    Soft,
    /// <summary>Grass and planting: darkens, no puddles.</summary>
    Plant,
    /// <summary>Open water: rain rings instead of splashes, no snow cover.</summary>
    Water
}

/// <summary>Maps terrain keys (tile_kinds.json) to <see cref="WeatherSurface"/>. Pure.</summary>
public static class WeatherSurfaces
{
    public static WeatherSurface Classify(string? terrainKey)
    {
        switch ((terrainKey ?? "").ToLowerInvariant())
        {
            case "plaza":
            case "cobble":
            case "sidewalk":
            case "asphalt":
            case "platform":
            case "granite":
            case "marble":
            case "polished":
            case "dock":
            case "monument":
                return WeatherSurface.Hard;
            case "path":
            case "dirt":
            case "gravel":
            case "mud":
            case "rubble":
            case "quarry":
            case "sand":
            case "rail":
                return WeatherSurface.Soft;
            case "grass":
            case "tallgrass":
            case "flowers":
            case "hedge":
            case "bush":
            case "tree":
                return WeatherSurface.Plant;
            case "water":
                return WeatherSurface.Water;
            default:
                return WeatherSurface.None;
        }
    }
}

/// <summary>A spot where a puddle forms. Sizes grow in stages as the map's puddle level rises past its threshold.</summary>
public readonly record struct PuddleSite(float X, float Y, int Shape, int MaxStage, float Threshold, bool Muddy);

/// <summary>Deterministic puddle placement for a map (same on every machine). Pure.</summary>
public static class PuddleSites
{
    public const int Shapes = 4;
    public const int Stages = 4;

    /// <param name="surfaceAt">Surface of tile (x, y); out-of-map must return <see cref="WeatherSurface.None"/>.</param>
    /// <param name="blocked">Solid tiles (props, walls): puddles keep off them.</param>
    public static List<PuddleSite> Generate(
        int width,
        int height,
        int tileSize,
        Func<int, int, WeatherSurface> surfaceAt,
        Func<int, int, bool> blocked,
        int seed)
    {
        var list = new List<PuddleSite>();
        for (var ty = 0; ty < height; ty++)
        for (var tx = 0; tx < width; tx++)
        {
            var s = surfaceAt(tx, ty);
            if (s is not (WeatherSurface.Hard or WeatherSurface.Soft) || blocked(tx, ty))
                continue;
            var h = Hash(tx, ty, seed);
            var density = s == WeatherSurface.Soft ? 0.062f : 0.044f;
            if (Unit(h) >= density)
                continue;

            // Puddles grow bigger where the neighbours are the same kind of ground (a low spot in a square).
            var room = 0;
            if (surfaceAt(tx - 1, ty) == s && !blocked(tx - 1, ty)) room++;
            if (surfaceAt(tx + 1, ty) == s && !blocked(tx + 1, ty)) room++;
            if (surfaceAt(tx, ty - 1) == s && !blocked(tx, ty - 1)) room++;
            if (surfaceAt(tx, ty + 1) == s && !blocked(tx, ty + 1)) room++;
            var h2 = Hash(tx, ty, seed ^ 0x68e31da4);
            var maxStage = Math.Clamp(1 + room * (int)(1 + Unit(h2) * 2f) / 2, 1, Stages);
            var jx = (Unit(Hash(tx, ty, seed + 17)) - 0.5f) * tileSize * 0.6f;
            var jy = (Unit(Hash(tx, ty, seed + 31)) - 0.5f) * tileSize * 0.5f;
            list.Add(new PuddleSite(
                tx * tileSize + tileSize / 2f + jx,
                ty * tileSize + tileSize / 2f + jy,
                (int)(h2 % Shapes),
                maxStage,
                Unit(Hash(tx, ty, seed + 53)) * 0.6f,
                s == WeatherSurface.Soft));
        }

        return list;
    }

    /// <summary>0 = dry, else 1..<see cref="PuddleSite.MaxStage"/>. Pure.</summary>
    public static int StageFor(in PuddleSite site, float level)
    {
        if (level <= site.Threshold)
            return 0;
        var u = (level - site.Threshold) / Math.Max(0.05f, 1f - site.Threshold);
        return Math.Clamp((int)MathF.Ceiling(u * site.MaxStage), 1, site.MaxStage);
    }

    public static uint Hash(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)seed * 0x9E3779B1u;
            h ^= (uint)x * 0x85EBCA77u;
            h = (h << 13) | (h >> 19);
            h ^= (uint)y * 0xC2B2AE3Du;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return h;
        }
    }

    public static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;
}
