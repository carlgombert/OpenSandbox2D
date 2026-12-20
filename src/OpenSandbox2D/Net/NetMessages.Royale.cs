namespace OpenSandbox2D.Net;

/// <summary>Guest → host: where I want to land (Battle Royale deploy map).</summary>
public sealed record RoyaleLandingMessage(int NetId, float X, float Y) : NetMessage;

public enum RoyaleRequestKind : byte
{
    Pickup = 0,
    OpenChest = 1,
    Consume = 2
}

/// <summary>
/// Guest → host: pick up loot <see cref="Id"/>, open chest <see cref="Id"/> (Text = ammo item ids carried,
/// comma separated, so the host can bias the ammo), or a heal/shield finished (Text = item id).
/// </summary>
public sealed record RoyaleRequestMessage(int NetId, RoyaleRequestKind Kind, int Id, string Text) : NetMessage;

/// <summary>Host → one guest: loot item granted to that guest's bag (already removed from the ground).</summary>
public sealed record RoyaleGrantMessage(int LootId, string ItemId, int Count, int Loaded) : NetMessage;

/// <summary>One stack sent over the wire; <see cref="Loaded"/> is a gun's magazine (−1 for none).</summary>
public sealed record RoyaleItemNet(string ItemId, int Count, int Loaded);

/// <summary>Guest → host: put these items on the ground (a drop toward a direction, or a spill when eliminated).</summary>
public sealed record RoyaleDropMessage(int NetId, float X, float Y, float DirX, float DirY, bool Spill,
    IReadOnlyList<RoyaleItemNet> Items) : NetMessage;

public enum RoyaleWorldOpKind : byte
{
    LootSpawn = 0,
    LootRemove = 1,
    LootCount = 2,
    ChestOpen = 3,
    ChestAdd = 4
}

/// <summary>
/// Host → guests: one change to the ground loot or the chests. For ChestOpen, <see cref="Count"/> is the best rarity;
/// for ChestAdd, <see cref="ItemId"/> is the chest kind and <see cref="Vz"/> its drop height.
/// </summary>
public sealed record RoyaleWorldOpMessage(RoyaleWorldOpKind Kind, int Id, string ItemId, int Count, float X, float Y,
    int Loaded, float Vx, float Vy, float Vz) : NetMessage;

/// <summary>Host → guests: the storm as it stands (sent once a second; guests interpolate the shrink between).</summary>
public sealed record RoyaleStormMessage(byte Phase, bool Shrinking, float Timer, float CenterX, float CenterY, float Radius,
    float NextX, float NextY, float NextRadius) : NetMessage;
