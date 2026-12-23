using OpenSandbox2D.Minigames;

namespace OpenSandbox2D.Tests;

public class CounterShiftTests
{
    [Fact]
    public void CustomersArriveAndARightTrayServesThem()
    {
        var shift = new CounterShift(productCount: 3, seed: 5);
        for (var i = 0; i < 40 && shift.At(0) is null && shift.At(1) is null && shift.At(2) is null; i++)
            shift.Update(0.1f);
        var slot = Enumerable.Range(0, CounterShift.Slots).First(s => shift.At(s) is not null);
        foreach (var p in shift.At(slot)!.Order)
            Assert.True(shift.Pick(p));
        Assert.Equal(slot, shift.MatchingSlot());
        var ev = shift.Serve(slot);
        Assert.Equal(CounterEventKind.Served, ev!.Value.Kind);
        Assert.Equal(1, shift.Served);
        Assert.Empty(shift.Tray);
    }

    [Fact]
    public void TheTrayHoldsThreeAndAWrongOrderIsNotServed()
    {
        var shift = new CounterShift(productCount: 3, seed: 11);
        for (var i = 0; i < 40 && shift.At(0) is null && shift.At(1) is null && shift.At(2) is null; i++)
            shift.Update(0.1f);
        Assert.True(shift.Pick(0));
        Assert.True(shift.Pick(0));
        Assert.True(shift.Pick(0));
        Assert.False(shift.Pick(1));

        var slot = Enumerable.Range(0, CounterShift.Slots).First(s => shift.At(s) is not null);
        var wantsThreeOfFirst = shift.At(slot)!.Order.Count == 3 && shift.At(slot)!.Order.All(p => p == 0);
        if (!wantsThreeOfFirst)
        {
            Assert.Equal(CounterEventKind.WrongOrder, shift.Serve(slot)!.Value.Kind);
            Assert.Equal(0, shift.Served);
        }
        shift.ClearTray();
        Assert.Empty(shift.Tray);
    }

    [Fact]
    public void AShiftEndsOnTimeAndGoodWorkGradesHigherThanNone()
    {
        var worked = new CounterShift(productCount: 3, seed: 3, seconds: 60f);
        worked.Simulate(70f);
        Assert.True(worked.IsOver);
        Assert.True(worked.Served > 5);

        var idle = new CounterShift(productCount: 3, seed: 3, seconds: 60f);
        for (var t = 0f; t < 70f; t += 0.1f)
            idle.Update(0.1f);
        Assert.True(idle.IsOver);
        Assert.Equal(0, idle.Served);
        Assert.True(idle.WalkedOut > 0);
        Assert.InRange(idle.Grade, 0, 100);
        Assert.True(worked.Grade > idle.Grade);
    }
}
