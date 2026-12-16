namespace OpenSandbox2D.World;

/// <summary>An item lying on the ground. Collected by walking over it once <see cref="Delay"/> runs out.</summary>
public sealed class WorldPickup
{
    public float X { get; set; }
    public float Y { get; set; }
    public string ItemId { get; }
    public int Count { get; set; }
    /// <summary>Seconds before it can be picked up (so a dropped item is not grabbed straight back).</summary>
    public float Delay { get; set; }
    public bool Alive { get; set; } = true;
    /// <summary>Loose cash from a body: goes to the wallet (<see cref="Amount"/> per count), not the inventory.</summary>
    public bool IsCash { get; init; }
    /// <summary>Dollars per count for cash pickups.</summary>
    public int Amount { get; init; } = 5;
    /// <summary>Pop-out motion: ground velocity, height above ground and its velocity.</summary>
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Z { get; set; }
    public float Vz { get; set; }
    public float Age { get; set; }
    public bool Landed => Z <= 0f && Vz == 0f;

    public WorldPickup(float x, float y, string itemId, int count = 1, float delay = 0f)
    {
        X = x;
        Y = y;
        ItemId = itemId;
        Count = Math.Max(1, count);
        Delay = delay;
    }
}
