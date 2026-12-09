namespace FreeTown.World;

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
    /// <summary>Loose cash from a body: goes to the wallet (5 per count), not the inventory.</summary>
    public bool IsCash { get; init; }

    public WorldPickup(float x, float y, string itemId, int count = 1, float delay = 0f)
    {
        X = x;
        Y = y;
        ItemId = itemId;
        Count = Math.Max(1, count);
        Delay = delay;
    }
}
