using System.Text.Json;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Fishing;

namespace OpenSandbox2D.Tests;

public class FishingTests
{
    private const float Dt = 1f / 60f;

    private static readonly FishingTuning Tuning = new();

    private static FishDef Easy => new() { Id = "sprat", Difficulty = 5, Behavior = FishBehavior.Smooth, MinCm = 6, MaxCm = 14 };

    private static FishingSession Session(params FishDef[] fish) =>
        new(Tuning, fish, () => 12f, new Random(7));

    /// <summary>Press, hold for <paramref name="holdSeconds"/>, release; returns once the bobber lands.</summary>
    private static void Cast(FishingSession s, float holdSeconds)
    {
        s.Update(Dt, false); // release the press that opened the session
        for (var t = 0f; t < holdSeconds; t += Dt)
            s.Update(Dt, true);
        s.Update(Dt, false);
        Assert.Equal(FishingPhase.Casting, s.Phase);
        for (var i = 0; i < 200 && s.Phase == FishingPhase.Casting; i++)
            s.Update(Dt, false);
    }

    private static void WaitForBite(FishingSession s)
    {
        for (var i = 0; i < 60 * 30 && s.Phase == FishingPhase.Waiting; i++)
            s.Update(Dt, false);
        Assert.Equal(FishingPhase.Bite, s.Phase);
    }

    [Fact]
    public void OpeningPress_DoesNotStartCharging()
    {
        var s = Session(Easy);
        s.Update(Dt, true);
        s.Update(Dt, true);
        Assert.Equal(FishingPhase.Ready, s.Phase);
        s.Update(Dt, false);
        s.Update(Dt, true);
        Assert.Equal(FishingPhase.Charging, s.Phase);
    }

    [Fact]
    public void Charging_PowerSweepsUpThenDown()
    {
        var s = Session(Easy);
        s.Update(Dt, false);
        s.Update(Dt, true);
        var peak = 0f;
        for (var t = 0f; t < 0.5f / Tuning.ChargeRate; t += Dt)
        {
            s.Update(Dt, true);
            peak = MathF.Max(peak, s.Power);
        }

        Assert.True(peak > 0.95f, $"peak {peak}");
        for (var t = 0f; t < 0.45f / Tuning.ChargeRate; t += Dt)
            s.Update(Dt, true);
        Assert.True(s.Power < 0.2f, $"power after sweep {s.Power}");
    }

    [Fact]
    public void Release_CastsFartherWithMorePower()
    {
        var weak = Session(Easy);
        Cast(weak, 0.05f);
        var strong = Session(Easy);
        Cast(strong, 0.5f / Tuning.ChargeRate);
        Assert.Equal(FishingPhase.Waiting, weak.Phase);
        Assert.True(strong.CastDistance > weak.CastDistance + 2f);
        Assert.InRange(strong.CastDistance, Tuning.CastMin, Tuning.CastMax);
    }

    [Fact]
    public void Waiting_PressReelsInEmpty()
    {
        var s = Session(Easy);
        Cast(s, 0.3f);
        s.Update(Dt, true);
        Assert.Equal(FishingPhase.Result, s.Phase);
        Assert.Equal(FishingOutcome.ReeledIn, s.Outcome);
        Assert.Contains(FishingCue.ReelIn, s.Cues);
    }

    [Fact]
    public void Bite_NotHooked_FishGetsAway()
    {
        var s = Session(Easy);
        Cast(s, 0.3f);
        WaitForBite(s);
        for (var t = 0f; t <= Tuning.BiteWindow + 0.05f; t += Dt)
            s.Update(Dt, false);
        Assert.Equal(FishingOutcome.Missed, s.Outcome);
    }

    [Fact]
    public void Junk_LandsWithoutReeling()
    {
        var s = Session(new FishDef { Id = "old_boot", Junk = true, MinCm = 26, MaxCm = 30 });
        Cast(s, 0.3f);
        WaitForBite(s);
        s.Update(Dt, true);
        Assert.Equal(FishingOutcome.Caught, s.Outcome);
        Assert.Equal("old_boot", s.Fish!.Id);
        Assert.InRange(s.CatchCm, 26, 30);
    }

    [Fact]
    public void Reeling_TrackingTheFish_Catches()
    {
        var s = Session(Easy);
        Cast(s, 0.3f);
        WaitForBite(s);
        s.Update(Dt, true);
        Assert.Equal(FishingPhase.Reeling, s.Phase);
        for (var i = 0; i < 60 * 30 && s.Phase == FishingPhase.Reeling; i++)
        {
            // simple tracker: hold while the fish is above the bar's middle
            var mid = s.Bar!.Position + s.Bar.Size * 0.5f;
            s.Update(Dt, s.FishMotion!.Position > mid || s.Bar.Velocity < -0.4f);
        }

        Assert.Equal(FishingOutcome.Caught, s.Outcome);
        Assert.InRange(s.CatchCm, 6, 14);
    }

    [Fact]
    public void Reeling_Ignored_HardFishEscapes()
    {
        var s = Session(new FishDef { Id = "mullet", Difficulty = 80, Behavior = FishBehavior.Floater });
        Cast(s, 0.3f);
        WaitForBite(s);
        s.Update(Dt, true);
        for (var i = 0; i < 60 * 30 && s.Phase == FishingPhase.Reeling; i++)
            s.Update(Dt, false);
        Assert.Equal(FishingOutcome.Escaped, s.Outcome);
        Assert.False(s.Perfect);
    }

    [Fact]
    public void Result_ReturnsToReady()
    {
        var s = Session(Easy);
        Cast(s, 0.3f);
        s.Update(Dt, true);
        for (var i = 0; i < 120 && s.Phase == FishingPhase.Result; i++)
            s.Update(Dt, false);
        Assert.Equal(FishingPhase.Ready, s.Phase);
    }

    [Fact]
    public void CatchBar_RisesWhenHeld_FallsAndStopsAtBottom()
    {
        var bar = new CatchBar(Tuning);
        for (var i = 0; i < 30; i++)
            bar.Update(Dt, true);
        Assert.True(bar.Position > 0.1f);
        for (var i = 0; i < 300; i++)
            bar.Update(Dt, true);
        Assert.Equal(1f - bar.Size, bar.Position, 0.001f);
        for (var i = 0; i < 600; i++)
            bar.Update(Dt, false);
        Assert.Equal(0f, bar.Position, 0.001f);
        Assert.Equal(0f, bar.Velocity, 0.001f);
    }

    [Fact]
    public void FishMotion_StaysInTrack()
    {
        foreach (var behavior in Enum.GetValues<FishBehavior>())
        {
            var m = new FishMotion(new FishDef { Difficulty = 100, Behavior = behavior }, new Random(3));
            for (var i = 0; i < 60 * 20; i++)
            {
                m.Update(Dt);
                Assert.InRange(m.Position, 0f, 1f);
            }
        }
    }

    [Fact]
    public void FishMotion_SinkerAveragesLowerThanFloater()
    {
        float Mean(FishBehavior b)
        {
            var m = new FishMotion(new FishDef { Difficulty = 50, Behavior = b }, new Random(11), 0.5f);
            var sum = 0f;
            const int n = 60 * 30;
            for (var i = 0; i < n; i++)
            {
                m.Update(Dt);
                sum += m.Position;
            }

            return sum / n;
        }

        Assert.True(Mean(FishBehavior.Sinker) + 0.3f < Mean(FishBehavior.Floater));
    }

    [Theory]
    [InlineData(5f, 21f, 12f, true)]
    [InlineData(5f, 21f, 22f, false)]
    [InlineData(20f, 5f, 23f, true)]
    [InlineData(20f, 5f, 2f, true)]
    [InlineData(20f, 5f, 12f, false)]
    public void BitesAt_HonoursWindowAndWrap(float from, float to, float hour, bool bites)
    {
        Assert.Equal(bites, new FishDef { FromHour = from, ToHour = to }.BitesAt(hour));
    }

    [Fact]
    public void Picker_SkipsFishOutsideTheirHours()
    {
        var day = new FishDef { Id = "day", FromHour = 6, ToHour = 18 };
        var night = new FishDef { Id = "night", FromHour = 20, ToHour = 4 };
        var rng = new Random(1);
        for (var i = 0; i < 50; i++)
            Assert.Equal("night", FishPicker.Pick(new[] { day, night }, 23f, 0.5f, 1f, rng)!.Id);
        Assert.Null(FishPicker.Pick(new[] { day, night }, 19f, 0.5f, 1f, rng));
    }

    [Fact]
    public void Picker_StrongCastFavoursHardFish()
    {
        var easy = new FishDef { Id = "easy", Difficulty = 0 };
        var hard = new FishDef { Id = "hard", Difficulty = 100 };
        Assert.True(FishPicker.WeightOf(hard, 1f, 1.2f) > FishPicker.WeightOf(hard, 0f, 1.2f));
        Assert.Equal(FishPicker.WeightOf(easy, 1f, 1.2f), FishPicker.WeightOf(easy, 0f, 1.2f));
    }

    [Fact]
    public void Catalog_Parse_SanitizesAndReadsBehavior()
    {
        var c = FishingCatalog.Parse("""
            { "spots": [ { "map": "beach", "x": 2, "y": 3, "w": 2, "h": 1 } ],
              "fish": [ { "id": "eel", "difficulty": 140, "behavior": "sinker", "minCm": 50, "maxCm": 10 } ] }
            """);
        var eel = c.Fish.Single();
        Assert.Equal(100f, eel.Difficulty);
        Assert.Equal(FishBehavior.Sinker, eel.Behavior);
        Assert.Equal(50, eel.MaxCm);
        Assert.NotNull(c.SpotAt("beach", 3, 3));
        Assert.Null(c.SpotAt("beach", 4, 3));
        Assert.Null(c.SpotAt("farm", 2, 3));
    }

    [Fact]
    public void Content_EveryFishIsAnItem_AndSpotsSitOnDockFacingWater()
    {
        var repo = FindRepoRoot();
        var catalog = FishingCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "fishing.json"));
        var items = ItemCatalog.LoadFromFile(Path.Combine(repo, "content", "data", "items.json"));
        Assert.NotEmpty(catalog.Fish);
        foreach (var f in catalog.Fish)
            Assert.True(items.TryGet(f.Id, out _), $"fish '{f.Id}' missing from items.json");

        foreach (var spot in catalog.Spots)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "content", "maps", $"{spot.Map}.json")));
            var w = doc.RootElement.GetProperty("width").GetInt32();
            var h = doc.RootElement.GetProperty("height").GetInt32();
            var tiles = doc.RootElement.GetProperty("tiles").EnumerateArray().Select(e => e.GetInt32()).ToArray();
            var coll = doc.RootElement.GetProperty("collision").EnumerateArray().Select(e => e.GetInt32()).ToArray();
            for (var y = spot.Y; y < spot.Y + spot.H; y++)
            for (var x = spot.X; x < spot.X + spot.W; x++)
                Assert.Equal(22, tiles[y * w + x]); // dock planks
            var walkable = 0;
            for (var y = spot.Y; y < spot.Y + spot.H; y++)
            for (var x = spot.X; x < spot.X + spot.W; x++)
                walkable += coll[y * w + x] == 0 ? 1 : 0;
            Assert.True(walkable >= spot.W, "spot must be mostly walkable");

            // a full cast south from the spot's front edge lands in open water
            var reach = (int)MathF.Ceiling(catalog.Tuning.CastMax);
            var cx = spot.X + spot.W / 2;
            for (var d = 1; d <= reach; d++)
            {
                var y = spot.Y + spot.H - 1 + d;
                Assert.True(y < h, $"cast leaves the map at row {y}");
                Assert.Equal(5, tiles[y * w + cx]); // water
            }
        }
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

        throw new InvalidOperationException("Repo root with items.json not found.");
    }
}
