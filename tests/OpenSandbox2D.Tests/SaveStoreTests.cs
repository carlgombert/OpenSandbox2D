using OpenSandbox2D.Core;
using OpenSandbox2D.Save;

namespace OpenSandbox2D.Tests;

public sealed class SaveStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "opensandbox2d_save_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static SaveData Sample(int day = 3, DateTime? at = null) => new()
    {
        SavedAtUtc = at ?? new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc),
        PlaySeconds = 4000,
        Day = day,
        Hour = 14.5f,
        MapId = "interior_home",
        TileX = 5,
        TileY = 6,
        LocationName = "Apartment 14",
        Health = 4,
        Wallet = 1240,
        SelectedHotbar = 2,
        Inventory = { new SavedStack { Slot = 0, Id = "pistol", Count = 1 }, new SavedStack { Slot = 12, Id = "bread", Count = 3 } },
        Flags = { "will_read", "heard_bet" },
        Stats = { ["intimidation"] = 2 },
        DeadNpcs = { "bg_cemetery_mourner" },
        Mode = "free",
        PoliceEnabled = false,
        Appearance = new SavedAppearance { Haircut = "crop", HairColor = "auburn", Outfit = "coat", Skin = "skinmid" }
    };

    [Fact]
    public void WriteThenRead_RoundTripsEveryField()
    {
        var store = new SaveStore(_root);
        store.Write(2, Sample());

        var back = store.TryRead(2);
        Assert.NotNull(back);
        Assert.Equal(3, back!.Day);
        Assert.Equal(14.5f, back.Hour);
        Assert.Equal("interior_home", back.MapId);
        Assert.Equal((5, 6), (back.TileX, back.TileY));
        Assert.Equal(1240, back.Wallet);
        Assert.Equal(2, back.SelectedHotbar);
        Assert.Equal(2, back.Inventory.Count);
        Assert.Equal("bread", back.Inventory[1].Id);
        Assert.Equal(12, back.Inventory[1].Slot);
        Assert.Contains("heard_bet", back.Flags);
        Assert.Equal(2, back.Stats["intimidation"]);
        Assert.Equal(new[] { "bg_cemetery_mourner" }, back.DeadNpcs);
        Assert.Equal("free", back.Mode);
        Assert.False(back.PoliceEnabled);
        Assert.Equal("auburn", back.Appearance!.HairColor);
        Assert.False(File.Exists(Path.Combine(store.SlotDir(2), "save.json.tmp")));
    }

    [Fact]
    public void List_ReportsEmptyFilledAndCorruptSlots()
    {
        var store = new SaveStore(_root);
        store.Write(1, Sample());
        Directory.CreateDirectory(store.SlotDir(3));
        File.WriteAllText(Path.Combine(store.SlotDir(3), "save.json"), "{ not json");

        var slots = store.List();
        Assert.Equal(SaveStore.SlotCount, slots.Count);
        Assert.NotNull(slots[0].Data);
        Assert.True(slots[1].IsEmpty);
        Assert.True(slots[2].Corrupt);
        Assert.False(slots[2].IsEmpty);
    }

    [Fact]
    public void TryRead_RejectsFutureVersion()
    {
        var store = new SaveStore(_root);
        var data = Sample();
        data.Version = SaveData.CurrentVersion + 1;
        store.Write(1, data);
        Assert.Null(store.TryRead(1));
    }

    [Fact]
    public void MostRecentAndFirstEmpty()
    {
        var store = new SaveStore(_root);
        Assert.Null(store.MostRecentSlot());
        Assert.Equal(1, store.FirstEmptySlot());

        store.Write(1, Sample(at: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)));
        store.Write(3, Sample(at: new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(3, store.MostRecentSlot());
        Assert.Equal(2, store.FirstEmptySlot());

        store.Delete(3);
        Assert.Equal(1, store.MostRecentSlot());
    }

    [Fact]
    public void Furniture_TravelsBetweenSessionAndSlots()
    {
        var store = new SaveStore(_root);
        File.WriteAllText(Path.Combine(store.SessionDir, "decor_interior_home.json"), "A");
        store.Write(1, Sample());
        Assert.Equal("A", File.ReadAllText(Path.Combine(store.SlotDir(1), "decor_interior_home.json")));

        // a new game empties the session; slot 1 keeps its copy
        store.ClearSession();
        Assert.Empty(Directory.GetFiles(store.SessionDir, "decor_*.json"));
        File.WriteAllText(Path.Combine(store.SessionDir, "decor_interior_lena.json"), "B");
        store.Write(2, Sample());
        Assert.False(File.Exists(Path.Combine(store.SlotDir(2), "decor_interior_home.json")));

        // loading slot 1 replaces the session's furniture with slot 1's
        store.LoadSessionFrom(1);
        Assert.True(File.Exists(Path.Combine(store.SessionDir, "decor_interior_home.json")));
        Assert.False(File.Exists(Path.Combine(store.SessionDir, "decor_interior_lena.json")));
    }

    [Fact]
    public void SlotOutOfRange_Throws()
    {
        var store = new SaveStore(_root);
        Assert.Throws<ArgumentOutOfRangeException>(() => store.SlotDir(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.SlotDir(SaveStore.SlotCount + 1));
    }

    [Fact]
    public void Settings_ClampAndRoundTrip()
    {
        var path = Path.Combine(_root, "settings.json");
        Assert.True(GameSettings.Load(path).AutosaveOnSleep);
        Assert.True(GameSettings.Load(path).FreePlayPolice);

        new GameSettings { Fullscreen = true, WindowScale = 9, Volume = -3, AutosaveOnSleep = false, FreePlayPolice = false }.Save(path);
        var s = GameSettings.Load(path);
        Assert.True(s.Fullscreen);
        Assert.Equal(GameSettings.MaxScale, s.WindowScale);
        Assert.Equal(0, s.Volume);
        Assert.False(s.AutosaveOnSleep);
        Assert.False(s.FreePlayPolice);

        File.WriteAllText(path, "garbage");
        Assert.Equal(3, GameSettings.Load(path).WindowScale);
    }

    [Theory]
    [InlineData(0, "0m")]
    [InlineData(59, "0m")]
    [InlineData(600, "10m")]
    [InlineData(7980, "2h 13m")]
    public void PlayTime_Formats(double seconds, string expected) =>
        Assert.Equal(expected, SaveFormat.PlayTime(seconds));

    [Fact]
    public void DayAndTime_Formats() =>
        Assert.Equal("Day 7, 19:00", SaveFormat.DayAndTime(7, 19.05f));
}

public class WorldClockDayTests
{
    [Fact]
    public void Day_RollsOverAtMidnight()
    {
        var clock = new WorldClock();
        clock.Configure(hoursPerRealSecond: 1f);
        clock.Restore(1, 23.5f);
        clock.Update(0.4f);
        Assert.Equal(1, clock.Day);
        clock.Update(0.2f);
        Assert.Equal(2, clock.Day);
        Assert.InRange(clock.Hour, 0.09f, 0.11f);
    }

    [Fact]
    public void Sleep_PastMidnightAdvancesDayOnce()
    {
        var clock = new WorldClock();
        clock.Restore(4, 22f);
        clock.AdvanceTo(6f);
        Assert.Equal(5, clock.Day);

        // already after midnight: the day rolled at 00:00, waking at 6 keeps it
        clock.Restore(4, 2f);
        clock.AdvanceTo(6f);
        Assert.Equal(4, clock.Day);
    }

    [Fact]
    public void Restore_ClearsPinnedHour()
    {
        var clock = new WorldClock();
        clock.SetHour(9f);
        Assert.True(clock.HourOverrideActive);
        clock.Restore(2, 15f);
        Assert.False(clock.HourOverrideActive);
        Assert.Equal(2, clock.Day);
        Assert.Equal(15f, clock.Hour);
    }
}
