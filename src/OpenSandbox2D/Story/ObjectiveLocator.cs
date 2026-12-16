using OpenSandbox2D.World;

namespace OpenSandbox2D.Story;

public enum MarkerKind
{
    /// <summary>The target itself is on this map.</summary>
    Here,
    /// <summary>A door that leads toward the target.</summary>
    Door,
    /// <summary>The ticket kiosk: the target is down the line.</summary>
    Train
}

/// <summary>A point on the current map to send the player to, in tile units (centre of the spot).</summary>
public sealed record ObjectiveMarker(MarkerKind Kind, float TileX, float TileY, string LabelEn, bool FollowsNpc = false);

/// <summary>Where an NPC is now (tile units, body centre).</summary>
public readonly record struct NpcSpot(string MapId, float TileX, float TileY, string NameEn);

/// <summary>
/// Turns an <see cref="ObjectiveTarget"/> into a marker on the map the player is on: the spot itself,
/// or the first door (or train) on the way there. Pure: the world is passed in as lookups.
/// </summary>
public sealed class ObjectiveLocator
{
    private readonly MapRouter _router;
    private readonly Func<string, NpcSpot?> _npc;
    private readonly Func<string, string> _placeName;

    public ObjectiveLocator(MapRouter router, Func<string, NpcSpot?> npc, Func<string, string> placeName)
    {
        _router = router;
        _npc = npc;
        _placeName = placeName;
    }

    public ObjectiveMarker? Locate(ObjectiveTarget? target, string currentMap, bool trainsRun)
    {
        if (target is null)
            return null;

        string goalMap;
        float? gx = target.X, gy = target.Y;
        var label = target.LabelEn;
        var follows = false;
        if (target.Npc is { } npcId)
        {
            if (_npc(npcId) is not { } spot)
                return null;
            goalMap = spot.MapId;
            gx = spot.TileX;
            gy = spot.TileY;
            label ??= spot.NameEn;
            follows = true;
        }
        else
        {
            goalMap = target.Map!;
        }

        if (string.Equals(goalMap, currentMap, StringComparison.OrdinalIgnoreCase))
        {
            // A whole-map target is reached by being there: nothing left to point at.
            return gx is { } x && gy is { } y
                ? new ObjectiveMarker(MarkerKind.Here, x, y, label ?? _placeName(goalMap), follows)
                : null;
        }

        if (_router.FirstStep(currentMap, goalMap, trainsRun) is not { } step)
            return null;
        var kind = step.Kind == MapLinkKind.Train ? MarkerKind.Train : MarkerKind.Door;
        var intoGoal = string.Equals(step.ToMap, goalMap, StringComparison.OrdinalIgnoreCase);
        var name = intoGoal && kind == MarkerKind.Door && target.LabelEn is { } own ? own : step.LabelEn ?? _placeName(step.ToMap);
        var caption = kind == MarkerKind.Train ? $"Train to {name}" : name;
        return new ObjectiveMarker(kind, step.X + 0.5f, step.Y + 0.5f, caption);
    }
}
