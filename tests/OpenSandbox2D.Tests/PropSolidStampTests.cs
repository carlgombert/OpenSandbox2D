using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class PropSolidStampTests
{
    [Fact]
    public void StampHitbox_MarksOverlappingTilesOnly()
    {
        // Hitbox 8×4 at sprite (4,12); feet (24,32), anchor (8,16) → world (20,28).
        var mask = new bool[4 * 4];
        var hb = new PropHitbox(4, 12, 8, 4);
        PropSolidStamp.StampHitbox(
            mask,
            mapWidth: 4,
            mapHeight: 4,
            tileSize: 16,
            propX: 24f,
            propY: 32f,
            anchorX: 8,
            anchorY: 16,
            hb);

        Assert.True(mask[1 * 4 + 1]);
        Assert.False(mask[0 * 4 + 1]);
        Assert.False(mask[1 * 4 + 0]);
        Assert.False(mask[1 * 4 + 2]);
    }

    [Fact]
    public void StampPoint_UsesTileUnderFeet()
    {
        var collision = new bool[4 * 4];
        PropSolidStamp.StampPoint(collision, 4, 4, 16, x: 24f, y: 32f);
        Assert.True(collision[1 * 4 + 1]);
    }
}

public class PropHitboxCollisionTests
{
    [Fact]
    public void PropDef_ParsesHitbox()
    {
        Palette.LoadDefaults();
        var json = """
            {
              "id": "crate",
              "width": 4,
              "height": 4,
              "anchorX": 2,
              "anchorY": 4,
              "hitbox": { "x": 1, "y": 2, "w": 2, "h": 2 },
              "chars": { ".": "", "a": "bark" },
              "pixels": [ "aa..", "aa..", "....", "...." ]
            }
            """;
        var def = PropDef.Parse(json);
        Assert.NotNull(def.Hitbox);
        Assert.Equal(1, def.Hitbox!.Value.X);
        Assert.Equal(2, def.Hitbox.Value.Y);
        Assert.Equal(2, def.Hitbox.Value.W);
        Assert.Equal(2, def.Hitbox.Value.H);
    }

    [Fact]
    public void MapLoader_SolidProp_UsesPixelBox_NotTileStamp()
    {
        Palette.LoadDefaults();
        var props = new Dictionary<string, PropDef>(StringComparer.OrdinalIgnoreCase)
        {
            ["tree"] = PropDef.Parse("""
                {
                  "id": "tree",
                  "width": 16,
                  "height": 16,
                  "anchorX": 8,
                  "anchorY": 16,
                  "hitbox": { "x": 6, "y": 12, "w": 4, "h": 4 },
                  "chars": { ".": "", "a": "bark" },
                  "pixels": [
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................",
                    "................"
                  ]
                }
                """)
        };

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
                { "prop": "tree", "x": 24, "y": 32, "solid": true }
              ]
            }
            """;

        var map = MapLoader.LoadFromJson(json, props: props);
        Assert.False(map.IsBlocked(1, 1)); // no tile stamp
        Assert.Single(map.SolidBoxes);
        // world = (24-8+6, 32-16+12) = (22, 28), size 4x4
        Assert.Equal(22f, map.SolidBoxes[0].X);
        Assert.Equal(28f, map.SolidBoxes[0].Y);
        Assert.Equal(4f, map.SolidBoxes[0].W);
        Assert.Equal(4f, map.SolidBoxes[0].H);

        // Body overlapping the box is blocked; beside it is free.
        Assert.True(Collision.OverlapsSolid(map, 20f, 26f, 4f, 4f));
        Assert.False(Collision.OverlapsSolid(map, 4f, 4f, 4f, 4f));
    }

    [Fact]
    public void Collision_ResolveHorizontal_StopsAtPropBox()
    {
        var map = new TileMap(
            "t",
            4,
            2,
            16,
            new int[8],
            new bool[8],
            0,
            0,
            solidBoxes: new[] { new WorldSolidBox(20f, 0f, 8f, 16f) });

        float x = 8f, y = 2f;
        Collision.Move(map, ref x, ref y, width: 8f, height: 8f, dx: 20f, dy: 0f);
        Assert.Equal(12f, x); // 20 - 8
        Assert.Equal(2f, y);
    }
}
