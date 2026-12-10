using FreeTown.Entities;
using FreeTown.Rendering;

namespace FreeTown.Net;

/// <summary>
/// Both ends of NPC replication. The host packs every NPC into a snapshot; a guest steers its copies toward
/// the latest snapshot each frame (its own NPC AI does not run). Pure.
/// </summary>
public sealed class NpcSync
{
    private const float SnapDistance = 40f;
    private const float FollowRate = 12f;

    private readonly Dictionary<string, NpcState> _targets = new(StringComparer.OrdinalIgnoreCase);

    public static NpcSnapshotMessage Capture(IEnumerable<Npc> npcs) =>
        new(npcs.Select(n => new NpcState(
            n.Id, n.MapId, n.X, n.Y, (byte)n.Facing, (byte)Math.Clamp(n.AnimFrame, 0, 255), n.IsMoving, n.Alerted,
            n.Health.Current)).ToList());

    /// <summary>Guest: remember the targets; positions jump when the NPC changed map or is far off.</summary>
    public void Apply(NpcSnapshotMessage snapshot, Func<string, Npc?> find)
    {
        foreach (var s in snapshot.Npcs)
        {
            if (find(s.Id) is not { } npc)
                continue;
            var jump = !string.Equals(npc.MapId, s.MapId, StringComparison.OrdinalIgnoreCase) ||
                       MathF.Abs(npc.X - s.X) > SnapDistance || MathF.Abs(npc.Y - s.Y) > SnapDistance;
            npc.MapId = s.MapId;
            if (jump)
            {
                npc.X = s.X;
                npc.Y = s.Y;
            }

            npc.Facing = Enum.IsDefined(typeof(Facing), (int)s.Facing) ? (Facing)s.Facing : npc.Facing;
            npc.AnimFrame = s.AnimFrame;
            npc.IsMoving = s.Moving;
            npc.Alerted = s.Alerted;
            npc.Health.Set(s.Health);
            _targets[s.Id] = s;
        }
    }

    /// <summary>Guest: glide every NPC toward its last snapshot position.</summary>
    public void Update(IEnumerable<Npc> npcs, float dt)
    {
        var k = 1f - MathF.Exp(-FollowRate * dt);
        foreach (var npc in npcs)
        {
            if (!_targets.TryGetValue(npc.Id, out var t))
                continue;
            npc.X += (t.X - npc.X) * k;
            npc.Y += (t.Y - npc.Y) * k;
        }
    }

    public void Clear() => _targets.Clear();
}
