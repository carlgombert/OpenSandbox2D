using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Tests;

public class TileVariantTests
{
    [Fact]
    public void Pick_IsDeterministic()
    {
        for (var i = 0; i < 50; i++)
        {
            var a = TileVariant.Pick("town_center", 3, 7, 4, westVariant: 1, northVariant: 2);
            var b = TileVariant.Pick("town_center", 3, 7, 4, westVariant: 1, northVariant: 2);
            Assert.Equal(a, b);
        }
    }

    [Fact]
    public void BakeGrid_RespectsAdjacency_ForNonBaseVariants()
    {
        const int w = 64;
        const int h = 64;
        const int variants = 4;
        var buf = new int[w * h];
        TileVariant.BakeGrid("map_a", w, h, variants, buf);

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var v = buf[y * w + x];
                Assert.InRange(v, 0, variants);
                if (v == 0)
                    continue;
                if (x > 0)
                    Assert.NotEqual(v, buf[y * w + (x - 1)]);
                if (y > 0)
                    Assert.NotEqual(v, buf[(y - 1) * w + x]);
            }
        }
    }

    [Fact]
    public void BakeGrid_BaseIsAboutSixtyPercent()
    {
        const int w = 128;
        const int h = 128;
        const int variants = 4;
        var buf = new int[w * h];
        TileVariant.BakeGrid("dist_map", w, h, variants, buf);

        var baseCount = buf.Count(v => v == 0);
        var ratio = baseCount / (double)buf.Length;
        Assert.InRange(ratio, 0.55, 0.65);
    }

    [Fact]
    public void BakeGrid_DifferentMapsDiffer()
    {
        const int w = 32;
        const int h = 32;
        var a = new int[w * h];
        var b = new int[w * h];
        TileVariant.BakeGrid("alpha", w, h, 3, a);
        TileVariant.BakeGrid("beta", w, h, 3, b);
        Assert.False(a.SequenceEqual(b));
    }

    [Fact]
    public void DefId_MapsIndexToSuffix()
    {
        Assert.Equal("grass_fill", TileVariant.DefId("grass_fill", 0));
        Assert.Equal("grass_fill_v2", TileVariant.DefId("grass_fill", 1));
        Assert.Equal("grass_fill_v5", TileVariant.DefId("grass_fill", 4));
    }

    [Fact]
    public void TintNoise_IsDeterministicAndQuantized()
    {
        var a = TintNoise.Level("town", 10, 12, 8f, 3);
        var b = TintNoise.Level("town", 10, 12, 8f, 3);
        Assert.Equal(a, b);
        Assert.InRange(a, 0, 2);
        Assert.Equal(1f, TintNoise.DarkenFactor(0, 3, 0.1f));
        Assert.True(TintNoise.DarkenFactor(2, 3, 0.1f) >= 0.9f - 0.0001f);
    }

    [Fact]
    public void DecalScatter_RespectsDensity()
    {
        var hits = 0;
        const int n = 5000;
        for (var i = 0; i < n; i++)
        {
            if (DecalScatter.PickIndex("m", i % 100, i / 100, density: 0.2f, decalCount: 3) >= 0)
                hits++;
        }

        var ratio = hits / (double)n;
        Assert.InRange(ratio, 0.15, 0.25);
    }

    [Fact]
    public void VariantGenerator_ProducesTinyEdits()
    {
        Palette.LoadDefaults();
        var baseJson = File.ReadAllText(Path.Combine(FindRepo(), "content", "tiles", "grass_fill.tile.json"));
        var json = TileVariantGenerator.GenerateJson(
            baseJson,
            "grass_fill_v2",
            1,
            new[] { "leaflight", "mossdark" },
            seed: 42);

        Assert.Contains("\"id\": \"grass_fill_v2\"", json);
        Assert.Contains("\"g\":", json);
    }

    private static string FindRepo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
                return dir.FullName;
            dir = dir.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}
