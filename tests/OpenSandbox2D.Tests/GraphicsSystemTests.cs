using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class GraphicsSystemTests
{
    [Fact]
    public void TileEdgeResolver_CollectsSidesAndCorners()
    {
        var rules = new TileEdgeRules(new[]
        {
            new TileEdgeRule("path", "grass", "grass_over_path")
        });

        // 3x3: center path, surrounded by grass
        int TileAt(int x, int y) => (x == 1 && y == 1) ? 2 : 1;

        string? KeyForId(int id) => id switch
        {
            1 => "grass",
            2 => "path",
            _ => null
        };

        var ids = TileEdgeResolver.CollectOverlayIds(
            rules,
            KeyForId,
            TileAt,
            3,
            3,
            1,
            1,
            2,
            _ => false);

        Assert.Contains("grass_over_path_n", ids);
        Assert.Contains("grass_over_path_e", ids);
        Assert.Contains("grass_over_path_s", ids);
        Assert.Contains("grass_over_path_w", ids);
        Assert.Contains("grass_over_path_ne", ids);
        Assert.Contains("grass_over_path_nw", ids);
        Assert.Contains("grass_over_path_se", ids);
        Assert.Contains("grass_over_path_sw", ids);
    }

    [Fact]
    public void PropDef_Parse_ReadsAnchors()
    {
        Palette.LoadDefaults();
        var json = """
            {
              "id": "tree",
              "width": 2,
              "height": 3,
              "anchorX": 1,
              "anchorY": 3,
              "chars": { ".": "", "a": "bark" },
              "pixels": [ "a.", "aa", "a." ]
            }
            """;

        var def = PropDef.Parse(json);
        Assert.Equal("tree", def.Id);
        Assert.Equal(2, def.Width);
        Assert.Equal(3, def.Height);
        Assert.Equal(1, def.AnchorX);
        Assert.Equal(3, def.AnchorY);
    }

    [Fact]
    public void MapLoader_LoadsObjects_AsSolidBoxes()
    {
        var json = """
            {
              "id": "tiny",
              "width": 4,
              "height": 3,
              "tileSize": 16,
              "tiles": [1,1,1,1, 1,1,1,1, 1,1,1,1],
              "collision": [0,0,0,0, 0,0,0,0, 0,0,0,0],
              "spawn": { "x": 1, "y": 1 },
              "objects": [
                { "prop": "tree_oak", "x": 24, "y": 32, "solid": true }
              ]
            }
            """;

        var map = MapLoader.LoadFromJson(json);
        Assert.Single(map.Objects);
        Assert.Equal("tree_oak", map.Objects[0].PropId);
        Assert.False(map.IsBlocked(1, 1)); // props no longer stamp tiles
        Assert.Single(map.SolidBoxes);
    }
}
