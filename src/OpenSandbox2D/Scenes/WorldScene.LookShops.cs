using OpenSandbox2D.Entities;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// The barber's chair and the fitting booth: spots on this map where the player can change their look.
/// The game decides whether the shop is open and opens the screen; the scene only finds the spot and asks.
/// </summary>
public sealed partial class WorldScene
{
    private WorldSpot? _nearbyLookShop;

    /// <summary>Look shop spots on this map (id = shop id), or null / empty when there are none.</summary>
    public Func<IReadOnlyList<WorldSpot>>? LookShopSpots { get; set; }

    private WorldSpot? FindNearbyLookShop()
    {
        if (LookShopSpots?.Invoke() is not { Count: > 0 } spots)
            return null;
        var ts = _map.TileSize;
        var px = (_player.X + Player.BodyWidth / 2f) / ts;
        var py = (_player.Y + Player.BodyHeight / 2f) / ts;
        return spots.FirstOrDefault(s => s.InReach(px, py));
    }
}
