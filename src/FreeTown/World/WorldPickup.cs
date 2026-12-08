namespace FreeTown.World;

public sealed class WorldPickup
{
    public float X { get; set; }
    public float Y { get; set; }
    public string ItemId { get; }
    public bool Alive { get; set; } = true;

    public WorldPickup(float x, float y, string itemId)
    {
        X = x;
        Y = y;
        ItemId = itemId;
    }
}
