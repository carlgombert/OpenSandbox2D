using FreeTown.World;

namespace FreeTown.Tests;

public class DoorTests
{
    [Fact]
    public void LoadFromJson_WithDoors_TryGetDoorWorks()
    {
        var json = """
            {
              "id": "with_door",
              "width": 4,
              "height": 3,
              "tileSize": 16,
              "tiles": [6,6,6,6, 6,1,7,6, 6,6,6,6],
              "collision": [1,1,1,1, 1,0,0,1, 1,1,1,1],
              "spawn": { "x": 1, "y": 1 },
              "doors": [
                { "x": 2, "y": 1, "target": "other", "spawnX": 1, "spawnY": 1 }
              ]
            }
            """;

        var map = MapLoader.LoadFromJson(json);

        Assert.True(map.TryGetDoor(2, 1, out var door));
        Assert.Equal("other", door.Target);
        Assert.Equal(1, door.SpawnX);
        Assert.False(map.TryGetDoor(1, 1, out _));
        Assert.False(map.IsBlocked(2, 1));
    }

    [Fact]
    public void LoadFromJson_DoorOnSolid_Throws()
    {
        var json = """
            {
              "id": "bad_door",
              "width": 2,
              "height": 2,
              "tileSize": 16,
              "tiles": [4, 4, 1, 1],
              "collision": [1, 1, 0, 0],
              "spawn": { "x": 0, "y": 1 },
              "doors": [
                { "x": 0, "y": 0, "target": "x", "spawnX": 0, "spawnY": 0 }
              ]
            }
            """;

        Assert.Throws<InvalidDataException>(() => MapLoader.LoadFromJson(json));
    }

    [Fact]
    public void LoadFromJson_DoorOutOfBounds_Throws()
    {
        var json = """
            {
              "id": "oob",
              "width": 2,
              "height": 2,
              "tileSize": 16,
              "tiles": [1, 1, 1, 1],
              "collision": [0, 0, 0, 0],
              "spawn": { "x": 0, "y": 0 },
              "doors": [
                { "x": 5, "y": 0, "target": "x", "spawnX": 0, "spawnY": 0 }
              ]
            }
            """;

        Assert.Throws<InvalidDataException>(() => MapLoader.LoadFromJson(json));
    }

    [Fact]
    public void ContentMaps_TownAndInteriors_LoadWithLinkedDoors()
    {
        var root = FindRepoRoot();
        var maps = Path.Combine(root, "content", "maps");
        var town = MapLoader.LoadFromFile(Path.Combine(maps, "town_center.json"));
        Assert.Equal(3, town.Doors.Count);

        foreach (var door in town.Doors)
        {
            var interior = MapLoader.LoadFromFile(Path.Combine(maps, $"{door.Target}.json"));
            Assert.NotEmpty(interior.Doors);
            Assert.Equal("town_center", interior.Doors[0].Target);
            Assert.False(interior.IsBlocked(interior.Doors[0].X, interior.Doors[0].Y));
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "FreeTown.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not find repo root from test output.");
    }
}
