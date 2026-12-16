using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Tests;

public class WalkAnimTests
{
    [Fact]
    public void FromDelta_PicksDominantAxis()
    {
        Assert.Equal(Facing.East, WalkAnim.FromDelta(1, 0.5f, Facing.South));
        Assert.Equal(Facing.West, WalkAnim.FromDelta(-1, 0.5f, Facing.South));
        Assert.Equal(Facing.South, WalkAnim.FromDelta(0.5f, 1, Facing.North));
        Assert.Equal(Facing.North, WalkAnim.FromDelta(0.5f, -1, Facing.South));
        Assert.Equal(Facing.South, WalkAnim.FromDelta(0, 0, Facing.South));
    }

    [Fact]
    public void Step_AdvancesWhileMoving_ResetsWhenIdle()
    {
        float t = 0;
        int frame = 0;
        WalkAnim.Step(true, WalkAnim.FrameDuration, ref t, ref frame);
        Assert.Equal(1, frame);

        WalkAnim.Step(false, 1f, ref t, ref frame);
        Assert.Equal(0, frame);
        Assert.Equal(0f, t);
    }

    [Fact]
    public void CharacterDef_SourceRect_MapsDirAndFrame()
    {
        Palette.LoadDefaults();
        // frameW=2, frameH=2, frames=2, dirs=south,east → sheet 4×4
        var rows = new List<string>();
        for (var y = 0; y < 4; y++)
            rows.Add(new string(y < 2 ? 's' : 'e', 4));

        var json = $$"""
            {
              "id": "demo",
              "frameWidth": 2,
              "frameHeight": 2,
              "frameCount": 2,
              "dirs": ["south", "east"],
              "chars": { "s": "skin", "e": "coat" },
              "pixels": {{System.Text.Json.JsonSerializer.Serialize(rows)}}
            }
            """;

        var def = CharacterDef.Parse(json);
        Assert.Equal(new Microsoft.Xna.Framework.Rectangle(0, 0, 2, 2), def.SourceRect(Facing.South, 0));
        Assert.Equal(new Microsoft.Xna.Framework.Rectangle(2, 0, 2, 2), def.SourceRect(Facing.South, 1));
        Assert.Equal(new Microsoft.Xna.Framework.Rectangle(0, 2, 2, 2), def.SourceRect(Facing.East, 0));
        // missing west/north fall back to row 0
        Assert.Equal(0, def.DirRow(Facing.West));
    }

    [Fact]
    public void BuildingPerspective_TwoNorthernRowsAreRoof()
    {
        // Column of 4 building tiles (west side → brick):
        // back roof, eave roof, upper, facade
        int TileAt(int x, int y)
        {
            if (x == 1 && y is >= 0 and <= 3)
                return 4;
            return 1;
        }

        Assert.Equal("building_facade_brick_alone", BuildingPerspective.PickBuildingDef(TileAt, 3, 5, 1, 3));
        Assert.Equal("building_upper_brick_alone", BuildingPerspective.PickBuildingDef(TileAt, 3, 5, 1, 2));
        Assert.Equal("building_roof_n", BuildingPerspective.PickBuildingDef(TileAt, 3, 5, 1, 1));
        Assert.Equal("building_roof_back_n", BuildingPerspective.PickBuildingDef(TileAt, 3, 5, 1, 0));
    }

    [Fact]
    public void BuildingPerspective_FiveTallKeepsWallUnderUpper()
    {
        int TileAt(int x, int y)
        {
            if (x == 1 && y is >= 0 and <= 4)
                return 4;
            return 1;
        }

        Assert.Equal("building_facade_brick_alone", BuildingPerspective.PickBuildingDef(TileAt, 3, 6, 1, 4));
        Assert.Equal("building_wall_brick_alone", BuildingPerspective.PickBuildingDef(TileAt, 3, 6, 1, 3));
        Assert.Equal("building_upper_brick_alone", BuildingPerspective.PickBuildingDef(TileAt, 3, 6, 1, 2));
        Assert.Equal("building_roof_n", BuildingPerspective.PickBuildingDef(TileAt, 3, 6, 1, 1));
        Assert.Equal("building_roof_back_n", BuildingPerspective.PickBuildingDef(TileAt, 3, 6, 1, 0));
    }

    [Fact]
    public void BuildingPerspective_EastFootprintUsesConcrete()
    {
        int TileAt(int x, int y)
        {
            if (x == 2 && y is >= 0 and <= 2)
                return 4;
            return 1;
        }

        // width 4 → mid=2; minX=2 is not < 2, so concrete
        Assert.Equal("building_facade_concrete_alone", BuildingPerspective.PickBuildingDef(TileAt, 4, 4, 2, 2));
    }

    [Fact]
    public void BuildingPerspective_StationUsesStationArt()
    {
        int TileAt(int x, int y)
        {
            if (x == 1 && y is >= 0 and <= 3)
                return BuildingPerspective.StationId;
            return 1;
        }

        Assert.Equal("station_facade_alone", BuildingPerspective.PickBuildingDef(TileAt, 3, 5, 1, 3));
        Assert.Equal("station_upper_alone", BuildingPerspective.PickBuildingDef(TileAt, 3, 5, 1, 2));
        Assert.Equal("station_roof_n", BuildingPerspective.PickBuildingDef(TileAt, 3, 5, 1, 1));
        Assert.Equal("station_roof_back_n", BuildingPerspective.PickBuildingDef(TileAt, 3, 5, 1, 0));
    }
}
