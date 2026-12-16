using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Tests;

public class SpriteArtTests
{
    [Fact]
    public void SpriteDef_Parse_RectangularBody()
    {
        Palette.LoadDefaults();
        var json = """
            {
              "id": "body",
              "width": 2,
              "height": 3,
              "chars": { ".": "", "s": "skin" },
              "pixels": [ "s.", "ss", "s." ]
            }
            """;

        var def = SpriteDef.Parse(json);

        Assert.Equal("body", def.Id);
        Assert.Equal(2, def.Width);
        Assert.Equal(3, def.Height);
        Assert.Equal(6, def.Pixels.Length);
        Assert.Equal(Palette.Skin, def.Pixels[0]);
        Assert.Equal(Microsoft.Xna.Framework.Color.Transparent, def.Pixels[1]);
    }

    [Fact]
    public void SpriteDef_Parse_SquareViaSize()
    {
        Palette.LoadDefaults();
        var json = """
            {
              "id": "face",
              "size": 2,
              "chars": { "a": "ash", "b": "blood" },
              "pixels": [ "ab", "ba" ]
            }
            """;

        var def = SpriteDef.Parse(json);

        Assert.Equal(2, def.Width);
        Assert.Equal(2, def.Height);
        Assert.Equal(Palette.Ash, def.Pixels[0]);
        Assert.Equal(Palette.Blood, def.Pixels[1]);
    }

    [Fact]
    public void ResolvePortraitId_PrefersExpressionThenNeutral()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "nina_neutral",
            "nina_happy"
        };

        Assert.Equal("nina_happy", SpriteDef.ResolvePortraitId("nina", "happy", ids.Contains));
        Assert.Equal("nina_neutral", SpriteDef.ResolvePortraitId("nina", "worried", ids.Contains));
        Assert.Equal("nina_neutral", SpriteDef.ResolvePortraitId("nina", "neutral", ids.Contains));
        Assert.Null(SpriteDef.ResolvePortraitId("ivan", "neutral", ids.Contains));
        Assert.Null(SpriteDef.ResolvePortraitId("", "neutral", ids.Contains));
    }

    [Fact]
    public void Palette_HasTwoHundredFiftySixColors()
    {
        Palette.LoadDefaults();
        Assert.Equal(256, Palette.Names.Count);                 // docs/art.md: "Palette (256 colors)"
        Assert.Equal(Palette.Skin, Palette.Named("skin"));
        Assert.Equal(Palette.Deepwater, Palette.Named("deepwater"));
        Assert.True(Palette.TryNamed("roof", out _));
        Assert.True(Palette.TryNamed("bricklight", out _));
        Assert.True(Palette.TryNamed("window", out _));
        Assert.True(Palette.TryNamed("canopy", out _));
        Assert.True(Palette.TryNamed("leafbright", out _));
        Assert.True(Palette.TryNamed("pinedark", out _));
    }
}
