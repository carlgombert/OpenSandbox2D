namespace FreeTown.World;

public sealed class WorldPickup
{
    public float X { get; set; }
    public float Y { get; set; }
    public string ItemId { get; }
    public bool Alive { get; set; } = true;
    /// <summary>Cash amount for "coin" pickups.</summary>
    public int Amount { get; init; } = 5;
    /// <summary>Pop-out motion: ground velocity, height above ground and its velocity.</summary>
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Z { get; set; }
    public float Vz { get; set; }
    public float Age { get; set; }
    public bool Landed => Z <= 0f && Vz == 0f;

    public WorldPickup(float x, float y, string itemId)
    {
        X = x;
        Y = y;
        ItemId = itemId;
    }
}
