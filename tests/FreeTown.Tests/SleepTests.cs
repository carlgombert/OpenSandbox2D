using FreeTown.Core;
using FreeTown.Decor;
using FreeTown.World;

namespace FreeTown.Tests;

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
}
