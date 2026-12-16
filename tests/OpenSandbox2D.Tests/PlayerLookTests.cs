using OpenSandbox2D.Looks;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Tests;

public class PlayerLookTests
{
    private const string Json = """
        {
          "default": { "haircut": "long", "hairColor": "black", "outfit": "suit", "skin": "tan" },
          "haircuts": [
            { "id": "short", "name": { "en": "Short" }, "sprite": "hair_short", "edge": "hair_short_edge" },
            { "id": "long", "name": { "en": "Long" }, "sprite": "hair_long" },
            { "id": "bald", "name": { "en": "Bald" }, "sprite": "hair_bald" }
          ],
          "hairColors": [
            { "id": "brown", "name": { "en": "Brown" }, "swatch": "soil", "remap": {} },
            { "id": "black", "name": { "en": "Black" }, "swatch": "coal", "remap": { "soil": "coal" } }
          ],
          "outfits": [
            { "id": "jacket", "name": { "en": "Work jacket" }, "sprite": "body_jacket" },
            { "id": "suit", "name": { "en": "Suit" }, "sprite": "body_suit" }
          ],
          "skins": [
            { "id": "light", "name": { "en": "Light" }, "swatch": "skin" },
            { "id": "tan", "name": { "en": "Tan" }, "swatch": "skintan" }
          ]
        }
        """;

    [Fact]
    public void Parse_ReadsOptionsAndDefault()
    {
        var c = LookCatalog.Parse(Json);
        Assert.Equal(3, c.Options(LookSlot.Haircut).Count);
        Assert.Equal("Work jacket", c.Options(LookSlot.Outfit)[0].NameEn);
        Assert.Equal("hair_short_edge", c.Options(LookSlot.Haircut)[0].EdgeSprite);
        Assert.Null(c.Options(LookSlot.Haircut)[1].EdgeSprite);
        Assert.Equal("coal", c.Options(LookSlot.HairColor)[1].Colors["soil"]);
        Assert.Empty(c.Options(LookSlot.Skin)[0].Colors);
        Assert.Equal(new PlayerAppearance("long", "black", "suit", "tan"), c.Default);
    }

    [Fact]
    public void Parse_BadDefaultFallsBackToFirstOptions()
    {
        var c = LookCatalog.Parse(Json.Replace("\"suit\", \"skin\"", "\"cape\", \"skin\""));
        Assert.Equal("jacket", c.Default.Outfit);
        Assert.Equal("long", c.Default.Haircut);
    }

    [Fact]
    public void Parse_RejectsEmptyOrDuplicateLists()
    {
        Assert.Throws<InvalidDataException>(() => LookCatalog.Parse(Json.Replace("\"id\": \"suit\"", "\"id\": \"jacket\"")));
        Assert.Throws<InvalidDataException>(() => LookCatalog.Parse("""{ "haircuts": [ { "id": "a" } ] }"""));
    }

    [Fact]
    public void Cycle_WrapsBothWays()
    {
        var c = LookCatalog.Parse(Json);
        var look = new PlayerAppearance("bald", "brown", "jacket", "light");
        Assert.Equal("short", c.Cycle(look, LookSlot.Haircut, 1).Haircut);
        Assert.Equal("long", c.Cycle(look, LookSlot.Haircut, -1).Haircut);
        Assert.Equal("bald", c.Cycle(look with { Haircut = "short" }, LookSlot.Haircut, -1).Haircut);
        Assert.Equal("suit", c.Cycle(look, LookSlot.Outfit, 3).Outfit);
        // Only the cycled slot changes.
        Assert.Equal(look with { Skin = "tan" }, c.Cycle(look, LookSlot.Skin, 1));
    }

    [Fact]
    public void Normalize_ReplacesUnknownIdsWithDefaults()
    {
        var c = LookCatalog.Parse(Json);
        var n = c.Normalize(new PlayerAppearance("mohawk", "BROWN", "cape", "light"));
        Assert.Equal(new PlayerAppearance("long", "brown", "suit", "light"), n);
        Assert.Equal("Suit", c.Selected(new PlayerAppearance("x", "x", "x", "x"), LookSlot.Outfit).NameEn);
    }

    [Fact]
    public void Random_UsesPickPerSlot()
    {
        var c = LookCatalog.Parse(Json);
        Assert.Equal(new PlayerAppearance("bald", "black", "suit", "tan"), c.Random(n => n - 1));
        Assert.Equal(new PlayerAppearance("short", "brown", "jacket", "light"), c.Random(_ => 0));
    }

    [Fact]
    public void Appearance_GetAndWithAreSlotwise()
    {
        var look = new PlayerAppearance("a", "b", "c", "d");
        Assert.Equal("c", look.Get(LookSlot.Outfit));
        Assert.Equal(new PlayerAppearance("a", "b", "c", "z"), look.With(LookSlot.Skin, "z"));
        Assert.Equal(new PlayerAppearance("a", "z", "c", "d"), look.With(LookSlot.HairColor, "z"));
    }

    [Fact]
    public void Store_RoundTripsAndKeepsOtherPlayers()
    {
        var dir = Path.Combine(Path.GetTempPath(), "opensandbox2d-looks-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = AppearanceStore.PathFor(dir);
            Assert.False(AppearanceStore.TryLoad(path, 0, out _));

            var host = new PlayerAppearance("long", "black", "suit", "tan");
            var guest = new PlayerAppearance("bald", "brown", "jacket", "light");
            AppearanceStore.Save(path, 0, host);
            AppearanceStore.Save(path, 2, guest);
            AppearanceStore.Save(path, 0, host with { Skin = "light" });

            Assert.True(AppearanceStore.TryLoad(path, 0, out var a));
            Assert.Equal(host with { Skin = "light" }, a);
            Assert.True(AppearanceStore.TryLoad(path, 2, out var b));
            Assert.Equal(guest, b);
            Assert.False(AppearanceStore.TryLoad(path, 1, out _));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Store_CorruptFileLoadsNothingAndCanBeOverwritten()
    {
        var path = Path.Combine(Path.GetTempPath(), "opensandbox2d-looks-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, "{ not json");
            Assert.False(AppearanceStore.TryLoad(path, 0, out _));
            AppearanceStore.Save(path, 0, new PlayerAppearance("a", "b", "c", "d"));
            Assert.True(AppearanceStore.TryLoad(path, 0, out var look));
            Assert.Equal("c", look.Outfit);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static readonly Color Clear = Color.Transparent;
    private static readonly Color Skin = new(200, 150, 120);
    private static readonly Color Coat = new(40, 60, 90);
    private static readonly Color Hair = new(90, 60, 30);
    private static readonly Color Edge = new(20, 10, 5);

    [Fact]
    public void Compose_LayersHairOverEdgeOverBody()
    {
        var body = new[] { Skin, Coat, Clear, Clear, Skin };
        var edge = new[] { Edge, Edge, Edge, Clear, Clear };
        var hair = new[] { Clear, Clear, Clear, Clear, Hair };
        var px = PlayerLookComposer.Compose(body, edge, hair, new Dictionary<Color, Color>(), new Dictionary<Color, Color>());
        // The edge covers the body (the bare head's skin outline turns into hair outline); hair always wins.
        Assert.Equal(new[] { Edge, Edge, Edge, Clear, Hair }, px);
    }

    [Fact]
    public void Compose_RemapsSkinFirstThenHair()
    {
        var tan = new Color(150, 100, 70);
        var black = new Color(10, 10, 10);
        var body = new[] { Skin, Coat, Clear };
        var hair = new[] { Clear, Clear, Hair };
        var skinMap = new Dictionary<Color, Color> { [Skin] = tan, [Hair] = Coat };
        var hairMap = new Dictionary<Color, Color> { [Hair] = black, [Skin] = Coat };
        var px = PlayerLookComposer.Compose(body, null, hair, skinMap, hairMap);
        // Each pixel is swapped once, against its layer colour: skin first, so the hair map never sees skin.
        Assert.Equal(new[] { tan, Coat, Coat }, px);
    }

    [Fact]
    public void ShippedLooks_ReferenceExistingSpritesAndPaletteColours()
    {
        var repo = FindRepoRoot();
        // Read palette names from the file: the static Palette is reloaded by tests running in parallel.
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "content", "data", "palette.json")));
        var palette = doc.RootElement.EnumerateArray().Select(e => e.GetProperty("name").GetString()!).ToHashSet();
        var c = LookCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "player_looks.json"));
        var sprites = Path.Combine(repo, "content", "sprites");
        foreach (var slot in Enum.GetValues<LookSlot>())
        {
            foreach (var o in c.Options(slot))
            {
                foreach (var id in new[] { o.Sprite, o.EdgeSprite })
                {
                    if (id is not null)
                        Assert.True(File.Exists(Path.Combine(sprites, id + ".character.json")), $"{slot} {o.Id}: missing {id}");
                }

                foreach (var name in o.Colors.Keys.Concat(o.Colors.Values).Append(o.Swatch).OfType<string>())
                    Assert.True(palette.Contains(name), $"{slot} {o.Id}: '{name}' is not a palette colour");
            }
        }

        Assert.All(c.Options(LookSlot.Haircut), o => Assert.NotNull(o.Sprite));
        Assert.All(c.Options(LookSlot.Outfit), o => Assert.NotNull(o.Sprite));
        Assert.Equal(c.Default, c.Normalize(c.Default));
        Assert.Contains(c.Options(LookSlot.Outfit), o => o.Id == "mil_woodland");
        Assert.Contains(c.Options(LookSlot.Outfit), o => o.Id == "mil_spetsnaz");
        Assert.Contains(c.Options(LookSlot.Outfit), o => o.Id == "mil_vdv");
        Assert.Contains(c.Options(LookSlot.Headgear), o => o.Id == "helmet_steel" && o.SuppressHair);
        Assert.Contains(c.Options(LookSlot.Headgear), o => o.Id == "beret_vdv" && !o.SuppressHair);
    }

    [Fact]
    public void Compose_HeadgearLayersOverHair_AndSuppressesHairWhenNull()
    {
        var helmet = new Color(70, 90, 60);
        var body = new[] { Skin, Coat, Skin };
        var hair = new[] { Hair, Clear, Clear };
        var head = new[] { helmet, Clear, Clear };
        var px = PlayerLookComposer.Compose(body, null, hair, new Dictionary<Color, Color>(), new Dictionary<Color, Color>(), null, head);
        Assert.Equal(new[] { helmet, Coat, Skin }, px);

        // When hair is suppressed (null), headgear still overlays body cleanly.
        var pxSup = PlayerLookComposer.Compose(body, null, null, new Dictionary<Color, Color>(), new Dictionary<Color, Color>(), null, head);
        Assert.Equal(new[] { helmet, Coat, Skin }, pxSup);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "items.json")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Repo root not found.");
    }
}
