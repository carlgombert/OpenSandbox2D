using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Net;

/// <summary>The guest's NPC list as <see cref="NpcSync"/> needs it: find, and add or remove runtime-spawned NPCs.</summary>
public interface INpcRoster
{
    Npc? Find(string id);
    IEnumerable<Npc> Dynamic { get; }
    void AddDynamic(Npc npc);
    void RemoveDynamic(string id);
}

/// <summary><see cref="INpcRoster"/> over the game's <see cref="NpcWorld"/>.</summary>
public sealed class NpcWorldRoster : INpcRoster
{
    private readonly NpcWorld _world;

    public NpcWorldRoster(NpcWorld world) => _world = world;

    public Npc? Find(string id) => _world.Find(id);
    public IEnumerable<Npc> Dynamic => _world.All.Where(n => n.IsDynamic);
    public void AddDynamic(Npc npc) => _world.AddDynamicNpc(npc);
    public void RemoveDynamic(string id) => _world.RemoveDynamicNpc(id);
}

/// <summary>
/// A fixed list as an <see cref="INpcRoster"/> (a guest's Arena bots): found and steered, never added or removed
/// here, since the match creates and clears them.
/// </summary>
public sealed class FixedNpcRoster : INpcRoster
{
    private readonly IReadOnlyList<Npc> _npcs;

    public FixedNpcRoster(IReadOnlyList<Npc> npcs) => _npcs = npcs;

    public Npc? Find(string id)
    {
        foreach (var n in _npcs)
        {
            if (string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase))
                return n;
        }

        return null;
    }

    public IEnumerable<Npc> Dynamic => Array.Empty<Npc>();
    public void AddDynamic(Npc npc) { }
    public void RemoveDynamic(string id) { }
}

/// <summary>
/// Both ends of NPC replication. The host packs every NPC into a snapshot; a guest steers its copies toward
/// the latest snapshot each frame (its own NPC AI does not run). NPCs the host spawned at runtime (militia
/// officers) arrive with <see cref="NpcSpawn"/> and are created on the guest, then removed when they drop out. Pure.
/// </summary>
public sealed class NpcSync
{
    private const float SnapDistance = 40f;
    private const float FollowRate = 12f;

    /// <summary>Same flash rate as the host's police units (PoliceSystem: LightPhase += dt * 7.5).</summary>
    public const float SirenRate = 7.5f;

    private readonly Dictionary<string, NpcState> _targets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, float> _sirens = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Guest: NPCs whose red/blue lights are on, with each one's light phase (radians).</summary>
    public IReadOnlyDictionary<string, float> Sirens => _sirens;

    /// <param name="sirenOn">Host: whether this NPC's siren lights are on (a militia unit with sirens, not standing down).</param>
    public static NpcSnapshotMessage Capture(IEnumerable<Npc> npcs, Func<Npc, bool>? sirenOn = null) =>
        new(npcs.Select(n => new NpcState(
            n.Id, n.MapId, n.X, n.Y, (byte)n.Anim.Facing, n.Anim.Packed, n.IsMoving, n.Alerted,
            n.Health.Current,
            n.IsDynamic
                ? new NpcSpawn(n.NameEn, n.SpriteId, n.ColorKey, n.Health.Max, n.IsPolice, n.ArenaWeaponId ?? n.CombatConfig?.WeaponId ?? "")
                : null,
            sirenOn?.Invoke(n) ?? false,
            n.InBed,
            (byte)n.BodyDamage.Severed)).ToList());

    /// <summary>Guest: remember the targets; positions jump when the NPC changed map or is far off.</summary>
    /// <param name="onSevered">Called with the parts an NPC already known here just lost, so they can fly off.</param>
    public void Apply(NpcSnapshotMessage snapshot, INpcRoster roster, Action<Npc, DismemberedParts>? onSevered = null)
    {
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in snapshot.Npcs)
        {
            present.Add(s.Id);
            var npc = roster.Find(s.Id);
            if (npc is null && s.Spawn is { } spawn)
            {
                npc = Create(s, spawn);
                roster.AddDynamic(npc);
            }

            if (npc is null)
                continue;
            var jump = !string.Equals(npc.MapId, s.MapId, StringComparison.OrdinalIgnoreCase) ||
                       MathF.Abs(npc.X - s.X) > SnapDistance || MathF.Abs(npc.Y - s.Y) > SnapDistance ||
                       npc.InBed != s.InBed ||      // climbing in or out of bed is a jump, not a glide
                       (npc.IsDead && s.Health > 0); // respawning cast character snaps cleanly into place
            npc.MapId = s.MapId;
            // A body someone carries follows the carrier here (WorldScene.ThrowNet), not the host's last snapshot.
            if (jump && !npc.BeingCarried)
            {
                npc.X = s.X;
                npc.Y = s.Y;
            }

            npc.Facing = Enum.IsDefined(typeof(Facing), (int)s.Facing) ? (Facing)s.Facing : npc.Facing;
            npc.AnimFrame = s.AnimFrame;
            npc.Anim.SetRemote(s.AnimFrame, npc.Facing);
            npc.IsMoving = s.Moving;
            npc.InBed = s.InBed;
            npc.Alerted = s.Alerted;
            npc.Health.Set(s.Health);
            var severed = (DismemberedParts)s.Severed;
            var fresh = severed & ~npc.BodyDamage.Severed;
            var known = _targets.ContainsKey(s.Id);
            npc.BodyDamage.SetSeveredAll(severed);
            if (known && fresh != DismemberedParts.None)
                onSevered?.Invoke(npc, fresh);
            _targets[s.Id] = s;
            if (!s.Siren)
                _sirens.Remove(s.Id);
            else if (!_sirens.ContainsKey(s.Id))
                _sirens[s.Id] = (StringComparer.OrdinalIgnoreCase.GetHashCode(s.Id) & 0xffff) / 65535f * MathF.Tau;
        }

        // A runtime NPC the host no longer has (an officer who stood down and left) leaves here too.
        foreach (var gone in roster.Dynamic.Where(n => !present.Contains(n.Id)).Select(n => n.Id).ToList())
        {
            roster.RemoveDynamic(gone);
            _targets.Remove(gone);
            _sirens.Remove(gone);
        }
    }

    /// <summary>
    /// Guest: the host's NPC fired at (<paramref name="targetX"/>, <paramref name="targetY"/>). Snapshots carry no
    /// aim, so the gun keeps pointing where it last fired; without this a guest saw every armed NPC aiming at them,
    /// even while the militia was shooting at another player.
    /// </summary>
    public static void AimAtShot(INpcRoster roster, string npcId, float targetX, float targetY)
    {
        if (roster.Find(npcId) is not { } npc)
            return;
        npc.AimTargetX = targetX;
        npc.AimTargetY = targetY;
    }

    /// <summary>Guest: glide every NPC toward its last snapshot position.</summary>
    public void Update(IEnumerable<Npc> npcs, float dt)
    {
        foreach (var id in _sirens.Keys.ToList())
            _sirens[id] = (_sirens[id] + dt * SirenRate) % MathF.Tau;

        var k = 1f - MathF.Exp(-FollowRate * dt);
        foreach (var npc in npcs)
        {
            if (npc.BeingCarried || !_targets.TryGetValue(npc.Id, out var t))
                continue;
            npc.X += (t.X - npc.X) * k;
            npc.Y += (t.Y - npc.Y) * k;
        }
    }

    public void Clear()
    {
        _targets.Clear();
        _sirens.Clear();
    }

    private static Npc Create(in NpcState s, NpcSpawn spawn)
    {
        // Fight panic + a weapon id is what makes an alerted officer draw a gun (WorldCombat.AddDrawables).
        var npc = new Npc(
            s.Id, "", spawn.NameEn, s.MapId, 0, 0, 16, dialogueId: "", colorKey: spawn.ColorKey,
            panic: PanicKind.Fight, maxHealth: Math.Max(1, spawn.MaxHealth), spriteId: spawn.SpriteId,
            combatConfig: string.IsNullOrEmpty(spawn.WeaponId) ? null : new CombatProfile { WeaponId = spawn.WeaponId })
        {
            IsPolice = spawn.IsPolice,
            IsDynamic = true
        };
        npc.X = s.X;
        npc.Y = s.Y;
        return npc;
    }
}
