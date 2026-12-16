using OpenSandbox2D.Core;

namespace OpenSandbox2D.Tests;

public class EventBusTests
{
    private readonly record struct Ping(string Value);

    [Fact]
    public void Publish_InvokesSubscriber()
    {
        var bus = new EventBus();
        string? got = null;
        bus.Subscribe<Ping>(p => got = p.Value);

        bus.Publish(new Ping("hi"));

        Assert.Equal("hi", got);
    }
}
