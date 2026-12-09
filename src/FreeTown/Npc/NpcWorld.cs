using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.World;

namespace FreeTown.NpcAi;

/// <summary>Host-owned NPC simulation. Ticks every NPC every frame.</summary>
public sealed class NpcWorld
{
    private readonly List<Entities.Npc> _npcs;
    private readonly List<ShotRequest> _pendingShots = new();
    private readonly Random _rng = new(7);
    private readonly Func<string, TileMap?> _mapLookup;

    public IReadOnlyList<Entities.Npc> All => _npcs;

    public NpcWorld(IEnumerable<Entities.Npc> npcs, Func<string, TileMap?> mapLookup)
    {
        _npcs = npcs.ToList();
        _mapLookup = mapLookup;
    }

    public IEnumerable<Entities.Npc> OnMap(string mapId) =>
        _npcs.Where(n => string.Equals(n.MapId, mapId, StringComparison.OrdinalIgnoreCase));

    public Entities.Npc? Find(string id) =>
        _npcs.FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));

    public void TickAll(
        float hour,
        float dt,
        float? threatX,
        float? threatY,
        string? threatMapId)
    {
        _pendingShots.Clear();
        foreach (var npc in _npcs)
        {
            NpcBrain.Tick(npc, hour, dt, _mapLookup, threatX, threatY, threatMapId, _rng, _pendingShots);
        }
    }

    /// <summary>
    /// After a time skip (sleep): resolve each living NPC's schedule for <paramref name="hour"/>
    /// and place them there, instead of having them walk across town in front of the player.
    /// </summary>
    public void SnapToSchedules(float hour)
    {
        TickAll(hour, 0f, null, null, null);
        _pendingShots.Clear();
        foreach (var npc in _npcs)
        {
            if (npc.IsDead || npc.Mode != NpcMode.Schedule || string.IsNullOrWhiteSpace(npc.SchedulePlaceId))
                continue;
            if (!npc.Places.TryGetValue(npc.SchedulePlaceId, out var place))
                continue;
            var map = _mapLookup(place.MapId);
            NpcBrain.TeleportToPlace(npc, place, map);
            npc.NeedsRepath = false;
        }
    }

    public IReadOnlyList<ShotRequest> DrainPendingShots()
    {
        if (_pendingShots.Count == 0)
            return Array.Empty<ShotRequest>();
        var copy = _pendingShots.ToList();
        _pendingShots.Clear();
        return copy;
    }

    public bool TryGotoPlace(string npcId, string placeId)
    {
        var npc = Find(npcId);
        if (npc is null || !npc.Places.TryGetValue(placeId, out var place))
            return false;
        var map = _mapLookup(place.MapId);
        NpcBrain.TeleportToPlace(npc, place, map);
        npc.SchedulePlaceId = placeId;
        npc.NeedsRepath = false;
        return true;
    }

    public void AlertNearbyOnMap(string mapId, float worldX, float worldY, float radius = NpcPanic.AlertRadius)
    {
        var r2 = radius * radius;
        foreach (var npc in OnMap(mapId))
        {
            if (npc.IsDead || npc.Panic == PanicKind.Ignore)
                continue;
            var cx = npc.X + Entities.Npc.BodyWidth / 2f;
            var cy = npc.Y + Entities.Npc.BodyHeight / 2f;
            var dx = cx - worldX;
            var dy = cy - worldY;
            if (dx * dx + dy * dy <= r2)
            {
                npc.Alerted = true;
                npc.Mode = NpcMode.Panic;
                npc.CalmTimer = 0f;
            }
        }
    }
}
