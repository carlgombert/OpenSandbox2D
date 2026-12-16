using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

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

    [Fact]
    public void LoadFromJson_ReadableProp_ParsesText()
    {
        var json = """
            {
              "id": "signs",
              "width": 2,
              "height": 2,
              "tileSize": 16,
              "tiles": [1, 1, 1, 1],
              "collision": [0, 0, 0, 0],
              "spawn": { "x": 0, "y": 0 },
              "objects": [
                {
                  "prop": "sign_municipal",
                  "x": 24,
                  "y": 20,
                  "solid": true,
                  "readable": true,
                  "text": { "ru": "Станция", "en": "Station" }
                }
              ]
            }
            """;

        var map = MapLoader.LoadFromJson(json);
        Assert.Single(map.Objects);
        var prop = map.Objects[0];
        Assert.True(prop.Readable);
        Assert.Equal("Станция", prop.TextRu);
        Assert.Equal("Station", prop.TextEn);
        Assert.True(prop.HasReadText);
    }

    [Fact]
    public void ReadablePropProbe_IsNear_UsesSpriteBounds()
    {
        var prop = new MapProp("sign", 40, 40, solid: true, readable: true, textRu: "а", textEn: "a");
        Assert.True(ReadablePropProbe.IsNear(prop, def: null, playerX: 28, playerY: 28, playerW: 12, playerH: 12));
        Assert.False(ReadablePropProbe.IsNear(prop, def: null, playerX: 80, playerY: 80, playerW: 12, playerH: 12));
    }
}
