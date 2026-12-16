using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Programmatic fill-variant authoring: scatter tiny pixel accents onto a base .tile.json.
/// </summary>
public static class TileVariantGenerator
{
    public static string GenerateJson(
        string baseJson,
        string variantId,
        int variantIndex,
        IReadOnlyList<string> accentPaletteNames,
        uint seed)
    {
        var root = JsonNode.Parse(baseJson)?.AsObject()
            ?? throw new InvalidDataException("Invalid base tile JSON.");

        var size = root["size"]?.GetValue<int>() ?? 16;
        var chars = root["chars"]?.AsObject()
            ?? throw new InvalidDataException("chars required.");
        var pixelsNode = root["pixels"]?.AsArray()
            ?? throw new InvalidDataException("pixels required.");

        var rows = new char[size][];
        for (var y = 0; y < size; y++)
        {
            var row = pixelsNode[y]?.GetValue<string>()
                ?? throw new InvalidDataException($"Missing pixel row {y}.");
            if (row.Length != size)
                throw new InvalidDataException($"Row {y} length {row.Length} != {size}.");
            rows[y] = row.ToCharArray();
        }

        // Majority opaque char (usually 'a').
        var counts = new Dictionary<char, int>();
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var ch = rows[y][x];
                var key = ch.ToString();
                if (!chars.TryGetPropertyValue(key, out var nameNode))
                    continue;
                var name = nameNode?.GetValue<string?>();
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                counts[ch] = counts.GetValueOrDefault(ch) + 1;
            }
        }

        var baseChar = counts.OrderByDescending(kv => kv.Value).First().Key;

        // Assign accent chars not already used.
        var used = new HashSet<char>(chars.Select(kv => kv.Key[0]));
        var accentChars = new List<(char ch, string palette)>();
        var next = 'g';
        foreach (var accent in accentPaletteNames)
        {
            while (used.Contains(next) || next == '.')
                next++;
            used.Add(next);
            accentChars.Add((next, accent));
            chars[next.ToString()] = accent;
            next++;
        }

        if (accentChars.Count == 0)
            throw new InvalidDataException("At least one accent palette name required.");

        var rng = new StableHash.Lcg(seed ^ (uint)(variantIndex * 7919));
        var changeCount = rng.NextInt(3, 9); // 3..8
        var changed = new HashSet<(int x, int y)>();

        for (var n = 0; n < changeCount; n++)
        {
            var cluster = rng.Chance(0.35f);
            var x = rng.NextInt(0, size);
            var y = rng.NextInt(0, size);
            if (rows[y][x] != baseChar)
            {
                n--;
                continue;
            }

            var accent = accentChars[rng.NextInt(0, accentChars.Count)].ch;
            Apply(rows, x, y, accent, changed);
            if (cluster)
            {
                var dir = rng.NextInt(0, 4);
                var nx = x + (dir == 1 ? 1 : dir == 3 ? -1 : 0);
                var ny = y + (dir == 0 ? 1 : dir == 2 ? -1 : 0);
                if (nx >= 0 && ny >= 0 && nx < size && ny < size && rows[ny][nx] == baseChar)
                    Apply(rows, nx, ny, accent, changed);
            }
        }

        root["id"] = variantId;
        var outPixels = new JsonArray();
        for (var y = 0; y < size; y++)
            outPixels.Add(new string(rows[y]));
        root["pixels"] = outPixels;

        var opts = new JsonSerializerOptions
        {
            WriteIndented = true,
            TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()
        };
        return root.ToJsonString(opts) + "\n";
    }

    public static void WriteVariantsForFill(
        string tilesDir,
        string baseFillId,
        int variantCount,
        IReadOnlyList<string> accents)
    {
        var basePath = Path.Combine(tilesDir, $"{baseFillId}.tile.json");
        var baseJson = File.ReadAllText(basePath);
        var seed = StableHash.Of(baseFillId);
        for (var i = 1; i <= variantCount; i++)
        {
            var id = TileVariant.DefId(baseFillId, i);
            var json = GenerateJson(baseJson, id, i, accents, seed);
            File.WriteAllText(
                Path.Combine(tilesDir, $"{id}.tile.json"),
                json,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
    }

    private static void Apply(char[][] rows, int x, int y, char accent, HashSet<(int, int)> changed)
    {
        if (!changed.Add((x, y)))
            return;
        rows[y][x] = accent;
    }
}
