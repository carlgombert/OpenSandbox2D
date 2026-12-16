using OpenSandbox2D.Core;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Scenes;

/// <summary>Walk-through exits: crossing a warp's tiles (the footbridge over the tracks) changes map with no key press.</summary>
public sealed partial class WorldScene
{
    private bool TryTakeWarp(Point tile)
    {
        if (!_map.TryGetWarp(tile.X, tile.Y, out var warp))
            return false;
        if (IsAquariumDefenseActive)
            return false;

        // Police treat a warp like a door: chasers follow you through it.
        NotifyPoliceDoorUsed(new Door(tile.X, tile.Y, warp.Target, warp.SpawnX, warp.SpawnY));
        _events.Publish(new MapChangeRequest(warp.Target, warp.SpawnX, warp.SpawnY));
        return true;
    }
}
