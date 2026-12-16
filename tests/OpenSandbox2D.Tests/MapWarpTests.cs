using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class MapWarpTests
{
    private const string MapWithWarp = """
        {
          "id": "edge",
          "width": 4,
          "height": 4,
          "tileSize": 16,
          "tiles": [1,1,1,1, 1,1,1,1, 1,1,1,1, 1,1,1,1],
          "collision": [1,1,1,1, 0,0,0,0, 0,0,0,0, 0,0,0,0],
          "spawn": { "x": 1, "y": 2 },
          "warps": [ { "x": 1, "y": 3, "w": 2, "h": 1, "target": "elsewhere", "spawnX": 5, "spawnY": 6 } ],
          "backdrop": { "id": "ridge", "horizon": 1 }
        }
        """;

    [Fact]
    public void LoadFromJson_ReadsWarpsAndBackdrop()
    {
        var map = MapLoader.LoadFromJson(MapWithWarp);

        Assert.True(map.TryGetWarp(2, 3, out var warp));
        Assert.Equal("elsewhere", warp.Target);
        Assert.Equal((5, 6), (warp.SpawnX, warp.SpawnY));
        Assert.False(map.TryGetWarp(0, 3, out _));
        Assert.False(map.TryGetWarp(1, 2, out _));

        Assert.NotNull(map.Backdrop);
        Assert.Equal("ridge", map.Backdrop!.Id);
        Assert.True(map.Backdrop.IsSky(0));
        Assert.False(map.Backdrop.IsSky(1));
        Assert.Equal(16, map.Backdrop.HorizonPixel(map.TileSize));
    }

    [Fact]
    public void LoadFromJson_WithoutWarps_HasNone()
    {
        var withoutWarps = MapWithWarp.Replace(
            "\"warps\": [ { \"x\": 1, \"y\": 3, \"w\": 2, \"h\": 1, \"target\": \"elsewhere\", \"spawnX\": 5, \"spawnY\": 6 } ],", "");
        Assert.DoesNotContain("warps", withoutWarps);
        var map = MapLoader.LoadFromJson(withoutWarps);
        Assert.Empty(map.Warps);
    }

    [Theory]
    [InlineData("\"x\": 1, \"y\": 3, \"w\": 2", "\"x\": 3, \"y\": 3, \"w\": 2")]   // runs off the east edge
    [InlineData("\"horizon\": 1", "\"horizon\": 4")]                            // horizon outside the map
    [InlineData("\"target\": \"elsewhere\"", "\"target\": \"\"")]
    public void LoadFromJson_RejectsBadWarpOrBackdrop(string from, string to)
    {
        Assert.Throws<InvalidDataException>(() => MapLoader.LoadFromJson(MapWithWarp.Replace(from, to)));
    }

    private static TileMap LoadContentMap(string id) =>
        MapLoader.LoadFromFile(Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content", "maps", $"{id}.json"));

    [Theory]
    [InlineData("town_center")]
    [InlineData("north_meadow")]
    public void ContentWarps_LandOnWalkableGround_OutsideAnyWarp(string mapId)
    {
        var map = LoadContentMap(mapId);
        Assert.NotEmpty(map.Warps);
        foreach (var warp in map.Warps)
        {
            for (var y = warp.Y; y < warp.Y + warp.H; y++)
            for (var x = warp.X; x < warp.X + warp.W; x++)
                Assert.False(map.IsBlocked(x, y), $"{mapId}: warp tile ({x},{y}) can't be walked onto");

            var target = LoadContentMap(warp.Target);
            Assert.False(target.IsBlocked(warp.SpawnX, warp.SpawnY),
                $"{mapId} -> {warp.Target}: arrival ({warp.SpawnX},{warp.SpawnY}) is blocked");
            // Arriving inside a warp would bounce you straight back.
            Assert.False(target.TryGetWarp(warp.SpawnX, warp.SpawnY, out _),
                $"{mapId} -> {warp.Target}: arrival sits inside a warp");
        }
    }

    [Fact]
    public void Bridge_LinksTownAndMeadowBothWays()
    {
        var town = LoadContentMap("town_center");
        var meadow = LoadContentMap("north_meadow");
        Assert.Contains(town.Warps, w => w.Target == "north_meadow");
        Assert.Contains(meadow.Warps, w => w.Target == "town_center");
        Assert.NotNull(meadow.Backdrop);
        Assert.Null(town.Backdrop);

        // The bridge stairs connect the town warp to the meadow below the tracks.
        var up = town.Warps.Single(w => w.Target == "north_meadow");
        for (var y = 0; y <= 10; y++)
            Assert.False(town.IsBlocked(up.X, y), $"town bridge blocked at row {y}");
    }
}
