using OpenSandbox2D.Core;
using OpenSandbox2D.Decor;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class SleepTests
{
    private static FurnitureCatalog Catalog() => new(
        new[]
        {
            new FurnitureDef("bed", "Кровать", "Bed", "bed", 2, 2, true, 120, use: "sleep"),
            new FurnitureDef("crate", "Ящик", "Crate", "crate", 1, 1, true, 25)
        });

    [Fact]
    public void FurnitureUseProbe_FindsAdjacentBedOnly()
    {
        var catalog = Catalog();
        var layout = new DecorLayout("interior_home", catalog);
        layout.Load(new[]
        {
            new PlacedFurniture("bed", 2, 3, 0),
            new PlacedFurniture("crate", 6, 3, 0)
        });

        // Next to the 2x2 bed (tiles 2..3, 3..4)
        Assert.NotNull(FurnitureUseProbe.FindAdjacent(layout, catalog, 4, 4, "sleep"));
        Assert.NotNull(FurnitureUseProbe.FindAdjacent(layout, catalog, 1, 2, "sleep"));

        // Next to the crate, far from the bed
        Assert.Null(FurnitureUseProbe.FindAdjacent(layout, catalog, 6, 4, "sleep"));
        Assert.Null(FurnitureUseProbe.FindAdjacent(layout, catalog, 10, 10, "sleep"));
    }

    [Fact]
    public void SleepTransition_FiresPeakOnceAndReturnsToIdle()
    {
        var sleep = new SleepTransition();
        Assert.False(sleep.Active);
        Assert.Equal(0f, sleep.Alpha);

        Assert.True(sleep.TryStart());
        Assert.False(sleep.TryStart());
        Assert.Equal(SleepPhase.FadingOut, sleep.Phase);

        var peaks = 0;
        for (var i = 0; i < 40; i++)
        {
            if (sleep.Update(0.1f))
                peaks++;
        }

        Assert.Equal(1, peaks);
        Assert.False(sleep.Active);
        Assert.Equal(SleepPhase.Idle, sleep.Phase);
        Assert.Equal(0f, sleep.Alpha);
    }

    [Fact]
    public void SleepTransition_HoursUntilWake_HandlesWrapAndExactWakeHour()
    {
        Assert.Equal(9f, SleepTransition.HoursUntilWake(22f), precision: 3);
        Assert.Equal(5f, SleepTransition.HoursUntilWake(2f), precision: 3);
        Assert.Equal(24f, SleepTransition.HoursUntilWake(7f), precision: 3);
    }

    [Fact]
    public void WorldClock_AdvanceTo_JumpsHourWithoutPinningOverride()
    {
        var clock = new WorldClock();
        clock.Configure(1f);
        clock.AdvanceTo(7f);

        Assert.Equal(7f, clock.Hour, precision: 3);
        Assert.False(clock.HourOverrideActive);

        clock.Update(2f);
        Assert.Equal(9f, clock.Hour, precision: 3);
    }

    // ---- choosing when to wake

    [Theory]
    [InlineData(22f, 7, 9f)]
    [InlineData(22f, 23, 1f)]
    [InlineData(14f, 21, 7f)]
    [InlineData(9.5f, 9, 23.5f)]
    [InlineData(7f, 7, 24f)]
    public void SleepPlan_HoursOfSleep_GoesToTheNextTimeTheClockReadsThatHour(float now, int wake, float hours) =>
        Assert.Equal(hours, SleepPlan.HoursOfSleep(now, wake), precision: 3);

    [Theory]
    [InlineData(22f, 7, "tomorrow morning")]
    [InlineData(10f, 15, "this afternoon")]
    [InlineData(14f, 19, "this evening")]
    [InlineData(19f, 22, "tonight")]
    [InlineData(22f, 2, "tonight")]
    [InlineData(3f, 4, "tonight")]
    [InlineData(18f, 13, "tomorrow afternoon")]
    [InlineData(23f, 20, "tomorrow evening")]
    [InlineData(23f, 22, "tomorrow night")]
    public void SleepPlan_WhenLabel_ReadsLikeAPerson(float now, int wake, string label) =>
        Assert.Equal(label, SleepPlan.WhenLabel(now, wake));

    [Fact]
    public void SleepPlan_LabelsAndWrap()
    {
        Assert.Equal(23, SleepPlan.Wrap(-1));
        Assert.Equal(0, SleepPlan.Wrap(24));
        Assert.Equal("07:00", SleepPlan.Clock(7));
        Assert.Equal("9 h of sleep", SleepPlan.DurationLabel(22f, 7));
        Assert.Equal("8 h 30 min of sleep", SleepPlan.DurationLabel(22.5f, 7));
        Assert.Equal("30 min of sleep", SleepPlan.DurationLabel(6.5f, 7));
        Assert.True(SleepPlan.NextDay(22f, 7));
        Assert.False(SleepPlan.NextDay(6.5f, 7));
    }

    [Fact]
    public void Clock_AdvanceToAChosenHour_RollsTheDayOnlyPastMidnight()
    {
        var clock = new WorldClock();
        clock.Restore(1, 22f);
        clock.AdvanceTo(23f);
        Assert.Equal(1, clock.Day);
        Assert.Equal(23f, clock.Hour, precision: 3);
        clock.AdvanceTo(9f);
        Assert.Equal(2, clock.Day);
        Assert.Equal(9f, clock.Hour, precision: 3);
    }
}
