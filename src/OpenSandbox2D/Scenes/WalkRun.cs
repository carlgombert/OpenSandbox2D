using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// A lead walk on the map (<see cref="WalkDef"/>): stand-ins for the walkers set off along the route in single file,
/// the first leading and the rest a few tiles behind on the same track. <see cref="WalkPacer"/> decides when they
/// stop for the player. The real people are hidden while it runs; the stand-ins go when it stops.
/// </summary>
public sealed class WalkRun
{
    private const int Spacing = 2;   // tiles between walkers in the file

    private sealed class Walker
    {
        public required WalkerDef Def;
        public required Npc Npc;
        /// <summary>Path tiles before the shared track: getting from where they stand onto it.</summary>
        public int Prefix;
        public int Lag;
    }

    private readonly List<Walker> _walkers = new();
    private readonly WalkPacer _pacer;
    private List<(int X, int Y)> _track = new();
    /// <summary>Track index at which each route point is reached.</summary>
    private readonly List<int> _routeAt = new();
    private int _leaderAt;
    private string? _bark;

    public WalkRun(WalkDef def)
    {
        Def = def;
        _pacer = new WalkPacer(def);
    }

    public WalkDef Def { get; }
    public bool Active => _walkers.Count > 0;
    public WalkPhase Phase => _pacer.Phase;

    /// <summary>The last route point the leader passed: the walk picks up here if the player comes back later.</summary>
    public int RoutePassed { get; private set; }

    public bool Hides(string npcId) => Active && _walkers.Any(w => string.Equals(w.Def.Npc, npcId, StringComparison.OrdinalIgnoreCase));

    /// <summary>The real NPC a stand-in walks for, or null if <paramref name="npcId"/> is not a walker.</summary>
    public string? RealIdOf(string npcId) =>
        _walkers.FirstOrDefault(w => string.Equals(w.Npc.Id, npcId, StringComparison.OrdinalIgnoreCase))?.Def.Npc;

    /// <summary>A line someone said this frame: (stand-in NPC id, text).</summary>
    public (string NpcId, string Text)? TakeBark()
    {
        if (_bark is null)
            return null;
        var b = _bark.Split('\n', 2);
        _bark = null;
        return (b[0], b[1]);
    }

    public void Start(TileMap map, NpcWorld npcs, int resumeFrom)
    {
        var nav = npcs.NavCache.GetOrBuild(map);
        resumeFrom = Math.Clamp(resumeFrom, 0, Def.Route.Count);
        var from = resumeFrom == 0 ? Def.Start : Def.Route[resumeFrom - 1];
        RoutePassed = resumeFrom;
        _track = new List<(int X, int Y)> { from };
        _routeAt.Clear();
        for (var i = 0; i < Def.Route.Count; i++)
        {
            if (i < resumeFrom)
            {
                _routeAt.Add(0);
                continue;
            }

            var (lx, ly) = _track[^1];
            var leg = GridPathfinder.FindPath(nav, lx, ly, Def.Route[i].X, Def.Route[i].Y);
            if (leg.Count > 0 && leg[0] == (lx, ly))
                leg.RemoveAt(0);
            if (leg.Count == 0 && (lx, ly) != Def.Route[i])
                leg.Add(Def.Route[i]);   // no path found: walk straight at it rather than freeze
            _track.AddRange(leg);
            _routeAt.Add(_track.Count - 1);
        }

        var ts = map.TileSize;
        for (var k = 0; k < Def.Walkers.Count; k++)
        {
            var w = Def.Walkers[k];
            // the file stands on the track behind its start, or bunched at the start where there is no track yet
            var (sx, sy) = Collision.ResolveWalkableSpawn(map, from.X, from.Y + Math.Min(k, 1));
            var npc = new Npc($"walk_{Def.Id}_{w.Npc}", "", w.Name, map.Id, sx, sy, ts, dialogueId: "", colorKey: "steel",
                maxHealth: 600, spriteId: w.Sprite, tier: NpcTier.Key)
            {
                IsDynamic = true,
                IsMissionAlly = true
            };
            npc.X += (k % 2 == 0 ? -1f : 1f) * Math.Min(k, 2) * 3f;   // not stacked on one pixel
            npcs.AddDynamicNpc(npc);
            var prefix = FindPathOrStraight(nav, sx, sy, from.X, from.Y);
            var path = new List<(int X, int Y)>(prefix);
            path.AddRange(_track.Skip(1));
            NpcMover.SetPath(npc, path);
            _walkers.Add(new Walker { Def = w, Npc = npc, Prefix = prefix.Count - 1, Lag = k * Spacing });
        }

        _leaderAt = 0;
    }

    private static List<(int X, int Y)> FindPathOrStraight(IWalkGrid nav, int sx, int sy, int gx, int gy)
    {
        if ((sx, sy) == (gx, gy))
            return new List<(int X, int Y)> { (gx, gy) };
        var p = GridPathfinder.FindPath(nav, sx, sy, gx, gy);
        return p.Count > 0 ? p : new List<(int X, int Y)> { (sx, sy), (gx, gy) };
    }

    public void Update(float dt, TileMap map, Player player)
    {
        if (!Active)
            return;
        var ts = map.TileSize;
        var px = (player.X + Player.BodyWidth / 2f) / ts;
        var py = (player.Y + Player.BodyHeight / 2f) / ts;
        var leader = _walkers[0];
        var leaderDone = leader.Npc.Path.Count == 0;
        var bark = _pacer.Update(Behind(px, py, ts), leaderDone, dt);
        if (bark is not null && _walkers.FirstOrDefault(w => string.Equals(w.Def.Npc, bark.Npc, StringComparison.OrdinalIgnoreCase)) is { } who)
            _bark = $"{who.Npc.Id}\n{bark.Text}";

        var leading = _pacer.Phase == WalkPhase.Leading;
        foreach (var w in _walkers)
        {
            var npc = w.Npc;
            var onTrack = npc.PathIndex - w.Prefix;          // track index this walker is heading for
            var free = w == leader
                ? leading
                : onTrack <= _leaderAt - w.Lag || npc.PathIndex <= w.Prefix;   // getting onto the track, or room ahead
            if (w != leader && npc.Path.Count == 0)
                free = false;
            if (free)
            {
                NpcMover.Step(npc, map, dt);
            }
            else
            {
                NpcLocomotion.StepStop(npc, map, dt);
                npc.AnimFrame = 0;
                if (!leading || npc.Path.Count == 0)
                {
                    // stopped for the player (or there): turn and look back at them
                    var dx = px * ts - (npc.X + Npc.BodyWidth / 2f);
                    var dy = py * ts - (npc.Y + Npc.BodyHeight / 2f);
                    npc.Facing = Math.Abs(dx) > Math.Abs(dy) ? (dx < 0 ? Facing.West : Facing.East) : (dy < 0 ? Facing.North : Facing.South);
                }
            }
        }

        // how far along the track the leader is (its PathIndex counts from the track's second tile)
        _leaderAt = leader.Npc.Path.Count == 0 ? _track.Count - 1 : Math.Max(0, leader.Npc.PathIndex - leader.Prefix);
        for (var i = RoutePassed; i < _routeAt.Count; i++)
        {
            if (_routeAt[i] > _leaderAt)
                break;
            RoutePassed = i + 1;
        }
    }

    /// <summary>Tiles the player trails the group by: to the nearest walker, or 0 if they are ahead of the leader.</summary>
    private float Behind(float px, float py, int ts)
    {
        var end = Def.Route[^1];
        var leader = _walkers[0].Npc;
        var lx = (leader.X + Npc.BodyWidth / 2f) / ts;
        var ly = (leader.Y + Npc.BodyHeight / 2f) / ts;
        var playerToEnd = Dist(px, py, end.X + 0.5f, end.Y + 0.5f);
        var leaderToEnd = Dist(lx, ly, end.X + 0.5f, end.Y + 0.5f);
        if (playerToEnd + 1f < leaderToEnd)
            return 0f;   // out in front: nobody waits for someone who is already ahead
        var nearest = float.MaxValue;
        foreach (var w in _walkers)
        {
            var wx = (w.Npc.X + Npc.BodyWidth / 2f) / ts;
            var wy = (w.Npc.Y + Npc.BodyHeight / 2f) / ts;
            nearest = Math.Min(nearest, Dist(px, py, wx, wy));
        }

        return nearest;
    }

    private static float Dist(float ax, float ay, float bx, float by) => MathF.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

    public void Stop(NpcWorld npcs)
    {
        foreach (var w in _walkers)
            npcs.RemoveDynamicNpc(w.Npc.Id);
        _walkers.Clear();
    }
}
