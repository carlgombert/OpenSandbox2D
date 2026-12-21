using Microsoft.Xna.Framework;
using OpenSandbox2D.Core;
using OpenSandbox2D.Debug;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Fishing;
using OpenSandbox2D.Net;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Save;
using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Tests;

public sealed class SeasonsTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not find OpenSandbox2D.sln");
    }

    [Fact]
    public void Calendar_TracksFourSeasonsAndYearRollover()
    {
        var clock = new WorldClock();
        clock.Restore(1, 12f);
        var cfg = new CalendarConfig { DaysPerSeason = 7, StartSeason = Season.Spring, StartDayOfSeason = 1 };
        var cal = new GameCalendar(cfg, () => clock.Day, () => clock.Hour);

        Assert.Equal(new CalendarDate(1, Season.Spring, 1), cal.Today);
        Assert.Equal("Spring 1", cal.Today.Short);

        clock.Restore(8, 12f);
        Assert.Equal(new CalendarDate(1, Season.Summer, 1), cal.Today);

        clock.Restore(15, 12f);
        Assert.Equal(new CalendarDate(1, Season.Fall, 1), cal.Today);

        clock.Restore(22, 12f);
        Assert.Equal(new CalendarDate(1, Season.Winter, 1), cal.Today);

        clock.Restore(29, 12f);
        Assert.Equal(new CalendarDate(2, Season.Spring, 1), cal.Today);
        Assert.Equal("Spring 1, Year 2", cal.Today.Long);
    }

    [Fact]
    public void Calendar_SetDate_MovesOffsetWithoutMutatingClockDay()
    {
        var clock = new WorldClock();
        clock.Restore(3, 10f);
        var cal = new GameCalendar(new CalendarConfig { DaysPerSeason = 10, StartSeason = Season.Summer }, () => clock.Day, () => clock.Hour);

        cal.SetDate(Season.Winter, 6);
        Assert.Equal(3, clock.Day);
        Assert.Equal(Season.Winter, cal.CurrentSeason);
        Assert.Equal(6, cal.DayOfSeason);
        Assert.True(cal.Offset > 0);
    }

    [Fact]
    public void Calendar_ISeasonSource_ExposesProgressAndClimate()
    {
        var clock = new WorldClock();
        clock.Restore(1, 12f);
        var cal = new GameCalendar(new CalendarConfig { DaysPerSeason = 10, StartSeason = Season.Winter }, () => clock.Day, () => clock.Hour);
        ISeasonSource src = cal;

        Assert.Equal(Season.Winter, src.CurrentSeason);
        Assert.Equal(1, src.DayOfSeason);
        Assert.Equal(10, src.DaysPerSeason);
        Assert.InRange(src.SeasonProgress, 0.04f, 0.06f);
        Assert.True(src.Climate.Snow > src.Climate.Rain);
    }

    [Fact]
    public void CalendarConfig_LoadsRealSeasonsJson()
    {
        var path = Path.Combine(FindRepoRoot(), "content", "data", "seasons.json");
        var cfg = CalendarConfig.LoadFromFile(path);

        Assert.True(cfg.DaysPerSeason >= 1);
        Assert.True(cfg.SunriseEarliest < cfg.SunriseLatest);
        Assert.True(cfg.SunsetEarliest < cfg.SunsetLatest);
        Assert.True(cfg.ClimateFor(Season.Winter).Snow > 0.2f);
        Assert.True(cfg.ClimateFor(Season.Summer).TempHighC > cfg.ClimateFor(Season.Winter).TempHighC);
    }

    [Fact]
    public void SunTimes_SummerHasLongerDayThanWinter_AndDaylightCurveIsMonotonic()
    {
        var clock = new WorldClock();
        var cfg = new CalendarConfig { DaysPerSeason = 10, StartSeason = Season.Spring };
        var cal = new GameCalendar(cfg, () => clock.Day, () => clock.Hour);

        cal.SetDate(Season.Summer, 5);
        var summer = cal.Sun;
        cal.SetDate(Season.Winter, 5);
        var winter = cal.Sun;

        Assert.True(summer.DayLength > winter.DayLength + 4f, $"summer={summer.DayLength:0.0}h winter={winter.DayLength:0.0}h");
        Assert.True(summer.Sunrise < winter.Sunrise);
        Assert.True(summer.Sunset > winter.Sunset);

        // DaylightCurve pins sunrise -> BaseSunrise and sunset -> BaseSunset, monotonically
        Assert.Equal(cfg.BaseSunrise, DaylightCurve.ToBaseHour(winter.Sunrise, winter, cfg.BaseSunrise, cfg.BaseSunset), 0.01f);
        Assert.Equal(cfg.BaseSunset, DaylightCurve.ToBaseHour(winter.Sunset, winter, cfg.BaseSunrise, cfg.BaseSunset), 0.01f);

        var prev = -1f;
        for (var h = 0f; h < 24f; h += 0.5f)
        {
            var mapped = DaylightCurve.ToBaseHour(h, winter, cfg.BaseSunrise, cfg.BaseSunset);
            Assert.True(mapped > prev, $"not monotonic at {h}: {mapped} <= {prev}");
            prev = mapped;
        }
    }

    [Fact]
    public void SeasonArt_RealTreeBuildingCropProps_UsePaletteOnlyAndTransformDistinctly()
    {
        var root = FindRepoRoot();
        Palette.Load(Path.Combine(root, "content", "data", "palette.json"));
        var paletteSet = new HashSet<Color>(Palette.All);

        var oak = PropDef.LoadFromFile(Path.Combine(root, "content", "props", "tree_oak.prop.json"));
        var pine = PropDef.LoadFromFile(Path.Combine(root, "content", "props", "tree_pine.prop.json"));
        var building = PropDef.LoadFromFile(Path.Combine(root, "content", "props", "buildings", "bld_shop.prop.json"));
        var corn = PropDef.LoadFromFile(Path.Combine(root, "content", "props", "crop_corn.prop.json"));

        // Summer is baseline (null = reuse base pixels)
        Assert.Null(SeasonArt.TransformProp(oak, new SeasonStage(Season.Summer, 1)));

        // Spring, Fall, Winter all transform and stay 100% within Palette.All
        foreach (var season in new[] { Season.Spring, Season.Fall, Season.Winter })
        {
            var stage = new SeasonStage(season, 1);
            foreach (var def in new[] { oak, pine, corn })
            {
                var px = SeasonArt.TransformProp(def, stage);
                Assert.NotNull(px);
                AssertAllPalette(px!, paletteSet, $"{def.Id}/{season}");
            }
        }

        // Winter oak is bare (fewer opaque pixels than full leafy summer oak) and has snow pixels
        var winterOak = SeasonArt.TransformProp(oak, new SeasonStage(Season.Winter, 1))!;
        var summerOpaque = oak.Pixels.Count(c => c.A > 0);
        var winterOpaque = winterOak.Count(c => c.A > 0);
        Assert.True(winterOpaque < summerOpaque * 0.65, $"Expected bare winter oak ({winterOpaque}) < 65% of summer ({summerOpaque})");
        Assert.Contains(winterOak, c => c == Palette.Named("white") || c == Palette.Named("frost"));

        // Winter pine retains evergreen needles AND gets snow caps
        var winterPine = SeasonArt.TransformProp(pine, new SeasonStage(Season.Winter, 1))!;
        Assert.Contains(winterPine, c => c == Palette.Named("pine") || c == Palette.Named("pinedark"));
        Assert.Contains(winterPine, c => c == Palette.Named("white") || c == Palette.Named("frost"));

        // Winter building roof gets snow cover
        var winterBld = SeasonArt.TransformProp(building, new SeasonStage(Season.Winter, 1))!;
        AssertAllPalette(winterBld, paletteSet, "bld_shop/winter");
        var roofPixels = winterBld.Take(building.Width * building.EffectiveHitbox.H);
        Assert.True(roofPixels.Count(c => c == Palette.Named("white") || c == Palette.Named("frost") || c == Palette.Named("ice")) > 200);
    }

    [Fact]
    public void SeasonNpcWardrobe_BuildsWinterCoatInPaletteAndPreservesHead()
    {
        var root = FindRepoRoot();
        Palette.Load(Path.Combine(root, "content", "data", "palette.json"));
        var paletteSet = new HashSet<Color>(Palette.All);

        Assert.True(SeasonNpcWardrobe.SupportsWinterCoat("npc_nina"));
        Assert.False(SeasonNpcWardrobe.SupportsWinterCoat("player"));
        Assert.False(SeasonNpcWardrobe.SupportsWinterCoat("npc_fish_carp"));

        var nina = CharacterDef.LoadFromFile(Path.Combine(root, "content", "sprites", "npc_nina.character.json"));
        var winter = SeasonNpcWardrobe.BuildWinterCoat(nina);

        AssertAllPalette(winter.Pixels, paletteSet, "npc_nina#winter");
        // Head rows (0..8) in first south frame stay identical
        for (var y = 0; y < 9; y++)
        for (var x = 0; x < 16; x++)
            Assert.Equal(nina.Pixels[y * nina.SheetWidth + x], winter.Pixels[y * winter.SheetWidth + x]);

        // Torso rows (10..17) change into winter coat/scarf
        var diff = 0;
        for (var y = 10; y <= 17; y++)
        for (var x = 0; x < 16; x++)
        {
            if (nina.Pixels[y * nina.SheetWidth + x] != winter.Pixels[y * winter.SheetWidth + x])
                diff++;
        }
        Assert.True(diff >= 20, $"Expected winter coat torso changes, got {diff}");
    }

    [Fact]
    public void Fishing_RespectsSeasonalAvailabilityAndWeights()
    {
        var path = Path.Combine(FindRepoRoot(), "content", "data", "fishing.json");
        var catalog = FishingCatalog.LoadFromFile(path);

        var mullet = catalog.Fish.Single(f => f.Id == "mullet");
        var herring = catalog.Fish.Single(f => f.Id == "herring");
        Assert.True(mullet.BitesIn(Season.Summer));
        Assert.False(mullet.BitesIn(Season.Winter));
        Assert.True(herring.BitesIn(Season.Winter));
        Assert.False(herring.BitesIn(Season.Summer));

        var rng = new Random(13);
        for (var i = 0; i < 100; i++)
        {
            var caught = FishPicker.Pick(catalog.Fish, 12f, 0.5f, 1.2f, rng, Season.Winter);
            Assert.NotNull(caught);
            Assert.NotEqual("mullet", caught!.Id);
            Assert.NotEqual("mackerel", caught.Id);
        }
    }

    [Fact]
    public void VendorsAndShops_FilterAndAddSeasonalStock()
    {
        var root = FindRepoRoot();
        var items = ItemCatalog.LoadFromFile(Path.Combine(root, "content", "data", "items.json"));
        var vendors = VendorCatalog.LoadFromFile(Path.Combine(root, "content", "data", "vendors.json"));
        vendors.Validate(items);

        Assert.True(vendors.TryGetForProp("kiosk_bread", out var bread));
        Assert.Contains(bread.StockFor(Season.Spring), o => o.ItemId == "spring_bun");
        Assert.DoesNotContain(bread.StockFor(Season.Winter), o => o.ItemId == "spring_bun");
        Assert.Contains(bread.StockFor(Season.Fall), o => o.ItemId == "apple_pie");
        Assert.Contains(bread.StockFor(Season.Winter), o => o.ItemId == "hot_tea");

        // Purchase respects season
        var wallet = new Wallet(100);
        var inv = new Inventory();
        Assert.Equal(VendorBuyResult.NotSold, VendorPurchase.TryBuy(bread, true, wallet, inv, "spring_bun", Season.Winter));
        Assert.Equal(VendorBuyResult.Bought, VendorPurchase.TryBuy(bread, true, wallet, inv, "spring_bun", Season.Spring));

        // Kvass barrel switches to hot tea in winter
        Assert.True(vendors.TryGetForProp("kvass_barrel", out var kvass));
        Assert.Contains(kvass.StockFor(Season.Summer), o => o.ItemId == "berry_compote");
        Assert.Contains(kvass.StockFor(Season.Winter), o => o.ItemId == "hot_tea");
        Assert.DoesNotContain(kvass.StockFor(Season.Winter), o => o.ItemId == "kvass");

        // ShopDef seasonal stock
        var shop = new ShopDef("s", "m", "r", "Shop", new[] { "bed" },
            seasonalStock: new Dictionary<Season, IReadOnlyList<string>> { [Season.Winter] = new[] { "coat_rack" } });
        Assert.True(shop.Sells("coat_rack", Season.Winter));
        Assert.False(shop.Sells("coat_rack", Season.Summer));
    }

    [Fact]
    public void SaveData_AndNetCodec_RoundTripCalendarOffset_AndHarnessParsesSeason()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "opensandbox2d_season_save_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SaveStore(tmp);
            store.Write(1, new SaveData { Day = 4, Hour = 15.5f, CalendarOffset = 23 });
            var loaded = store.TryRead(1);
            Assert.NotNull(loaded);
            Assert.Equal(23, loaded!.CalendarOffset);
        }
        finally
        {
            if (Directory.Exists(tmp))
                Directory.Delete(tmp, recursive: true);
        }

        var clk = new ClockMessage(5, 18.25f, CalendarOffset: 17);
        Assert.Equal(clk, NetCodec.Decode(NetCodec.Encode(clk)));

        var look = new NetLook("crop", "black", "jacket", "fair");
        var welcome = new WelcomeMessage(2, 5, 18.25f, "town_center", 40, 14, Array.Empty<string>(), new[] { new RosterEntry(0, look) }, true, CalendarOffset: 17);
        var welcomeBack = Assert.IsType<WelcomeMessage>(NetCodec.Decode(NetCodec.Encode(welcome)));
        Assert.Equal(17, welcomeBack.CalendarOffset);

        Assert.True(HarnessArgs.TryParse(new[] { "--shot", "town_center", "300,200", "/tmp/out.png", "--season", "winter:5" }, out var args, out var err), err);
        Assert.Equal("winter:5", args.Season);
    }

    private static void AssertAllPalette(Color[] pixels, HashSet<Color> palette, string label)
    {
        foreach (var c in pixels)
        {
            if (c.A == 0)
                continue;
            Assert.True(palette.Contains(c), $"{label}: non-palette pixel ({c.R},{c.G},{c.B},{c.A})");
        }
    }
}
