using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Tests;

public class TileArtTests
{
    [Fact]
    public void TileDef_Parse_MapsCharsToPalette()
    {
        Palette.LoadDefaults();
        var json = """
            {
              "id": "demo",
              "size": 2,
              "chars": { ".": "", "m": "moss", "i": "ink" },
              "pixels": [ "m.", "i." ]
            }
            """;

        var def = TileDef.Parse(json);

        Assert.Equal("demo", def.Id);
        Assert.Equal(2, def.Size);
        Assert.Equal(Palette.Moss, def.Pixels[0]);
        Assert.Equal(Microsoft.Xna.Framework.Color.Transparent, def.Pixels[1]);
        Assert.Equal(Palette.Ink, def.Pixels[2]);
    }

    [Fact]
    public void TileDef_Parse_UnknownChar_Throws()
    {
        Palette.LoadDefaults();
        var json = """
            {
              "id": "bad",
              "size": 1,
              "chars": { "a": "moss" },
              "pixels": [ "x" ]
            }
            """;

        Assert.Throws<InvalidDataException>(() => TileDef.Parse(json));
    }

    [Fact]
    public void AutotileSet_Resolve_UsesMaskThenFallback()
    {
        var json = """
            {
              "key": "grass",
              "tileId": 1,
              "fallback": "grass_fill",
              "masks": { "0": "grass_alone", "15": "grass_fill" }
            }
            """;

        var set = AutotileSet.Parse(json);

        Assert.Equal("grass_alone", set.Resolve(0));
        Assert.Equal("grass_fill", set.Resolve(15));
        Assert.Equal("grass_fill", set.Resolve(7));
    }

    [Fact]
    public void AutotileMask_Compute_FourNeighbors()
    {
        // 3x3 all grass (id 1) except center is still 1; surround with path (2) on east only of center.
        int TileAt(int x, int y)
        {
            if (x == 2 && y == 1)
                return 2;
            return 1;
        }

        var mask = AutotileMask.Compute(TileAt, 3, 3, 1, 1, 1);
        Assert.Equal(AutotileMask.North | AutotileMask.South | AutotileMask.West, mask);
        Assert.Equal(0, mask & AutotileMask.East);
    }

    [Fact]
    public void AutotileMask_OutOfBounds_CountsAsMatch()
    {
        int TileAt(int x, int y) => 1;
        var mask = AutotileMask.Compute(TileAt, 1, 1, 0, 0, 1);
        Assert.Equal(15, mask);
    }

    [Fact]
    public void TileCatalog_ResolvesAutotileAndSingle()
    {
        Palette.LoadDefaults();
        var fill = TileDef.Parse("""
            {"id":"grass_fill","size":1,"chars":{"m":"moss"},"pixels":["m"]}
            """);
        var alone = TileDef.Parse("""
            {"id":"grass_alone","size":1,"chars":{"m":"moss"},"pixels":["m"]}
            """);
        var door = TileDef.Parse("""
            {"id":"door","size":1,"chars":{"t":"teal"},"pixels":["t"]}
            """);
        var set = AutotileSet.Parse("""
            {"key":"grass","tileId":1,"fallback":"grass_fill","masks":{"0":"grass_alone"}}
            """);

        var catalog = new TileCatalog(
            new[] { fill, alone, door },
            new[] { set },
            new Dictionary<int, string> { [7] = "door" });

        Assert.True(catalog.TryResolve(1, 0, out var a));
        Assert.Equal("grass_alone", a.Id);
        Assert.True(catalog.TryResolve(1, 15, out var b));
        Assert.Equal("grass_fill", b.Id);
        Assert.True(catalog.TryResolve(7, 0, out var d));
        Assert.Equal("door", d.Id);
        Assert.False(catalog.TryResolve(99, 0, out _));
    }
}
