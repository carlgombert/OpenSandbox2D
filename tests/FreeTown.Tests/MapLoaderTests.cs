using FreeTown.World;

namespace FreeTown.Tests;

public class MapLoaderTests
{
    [Fact]
    public void LoadFromJson_ValidMap_ReturnsTileMap()
    {
        var json = """
            {
              "id": "tiny",
              "width": 3,
              "height": 2,
              "tileSize": 16,
              "tiles": [1, 1, 4, 2, 2, 1],
              "collision": [0, 0, 1, 0, 0, 0],
              "spawn": { "x": 1, "y": 1 }
            }
            """;

        var map = MapLoader.LoadFromJson(json);

        Assert.Equal("tiny", map.Id);
        Assert.Equal(3, map.Width);
        Assert.Equal(2, map.Height);
        Assert.Equal(4, map.TileAt(2, 0));
        Assert.True(map.IsBlocked(2, 0));
        Assert.False(map.IsBlocked(1, 1));
        Assert.Equal(1, map.SpawnX);
        Assert.Equal(1, map.SpawnY);
    }

    [Fact]
    public void LoadFromJson_WrongTileCount_Throws()
    {
        var json = """
            {
              "id": "bad",
              "width": 2,
              "height": 2,
              "tileSize": 16,
              "tiles": [1, 1, 1],
              "collision": [0, 0, 0, 0],
              "spawn": { "x": 0, "y": 0 }
            }
            """;

        Assert.Throws<InvalidDataException>(() => MapLoader.LoadFromJson(json));
    }
}
