using System.Text;
using System.Text.Json.Nodes;

namespace FreeTown.Rendering;

/// <summary>Minimal programmatic decals (4–12 px) as SpriteDef JSON.</summary>
public static class DecalGenerator
{
    public static readonly (string id, int w, int h, string[] accents)[] Specs =
    {
        ("pebble", 4, 3, new[] { "ash", "concrete", "slate" }),
        ("crack", 8, 4, new[] { "ink", "slate", "charcoal" }),
        ("tuft", 5, 5, new[] { "moss", "leaf", "weed" }),
        ("leaf", 5, 4, new[] { "leaf", "leaflight", "drygrass" }),
        ("litter", 6, 4, new[] { "paper", "dust", "ash" }),
        ("stain", 7, 5, new[] { "soildark", "mud", "bark" }),
        ("puddle", 8, 5, new[] { "river", "deepwater", "night" }),
        ("crumb", 3, 3, new[] { "dust", "sand", "soil" }),
        ("twig", 7, 3, new[] { "bark", "wood", "soildark" }),
        ("spot", 4, 4, new[] { "mossdark", "weed", "ash" })
    };

    public static string GenerateJson(string id, int width, int height, IReadOnlyList<string> accents, uint seed)
    {
        var chars = new Dictionary<string, string?> { ["."] = "" };
        var accentChars = new List<char>();
        var ch = 'a';
        foreach (var accent in accents)
        {
            chars[ch.ToString()] = accent;
            accentChars.Add(ch);
            ch++;
        }

        var rows = new char[height][];
        for (var y = 0; y < height; y++)
        {
            rows[y] = new char[width];
            for (var x = 0; x < width; x++)
                rows[y][x] = '.';
        }

        var rng = new StableHash.Lcg(seed);
        var pixels = rng.NextInt(3, Math.Min(9, width * height));
        for (var n = 0; n < pixels; n++)
        {
            var x = rng.NextInt(0, width);
            var y = rng.NextInt(0, height);
            var accent = accentChars[rng.NextInt(0, accentChars.Count)];
            rows[y][x] = accent;
            if (rng.Chance(0.4f))
            {
                var nx = Math.Clamp(x + rng.NextInt(-1, 2), 0, width - 1);
                var ny = Math.Clamp(y + rng.NextInt(-1, 2), 0, height - 1);
                rows[ny][nx] = accent;
            }
        }

        var root = new JsonObject
        {
            ["id"] = id,
            ["width"] = width,
            ["height"] = height,
            ["chars"] = new JsonObject(chars.ToDictionary(
                kv => kv.Key,
                kv => (JsonNode?)JsonValue.Create(kv.Value))),
            ["pixels"] = new JsonArray(rows.Select(r => (JsonNode?)new string(r)).ToArray())
        };

        var opts = new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()
        };
        return root.ToJsonString(opts) + "\n";
    }

    public static void WriteAll(string decalsDir)
    {
        Directory.CreateDirectory(decalsDir);
        foreach (var spec in Specs)
        {
            var json = GenerateJson(spec.id, spec.w, spec.h, spec.accents, StableHash.Of(spec.id));
            File.WriteAllText(
                Path.Combine(decalsDir, $"{spec.id}.decal.json"),
                json,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
    }
}
