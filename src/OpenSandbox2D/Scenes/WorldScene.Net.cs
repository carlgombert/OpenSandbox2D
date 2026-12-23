using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Rendering.Fx;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// LAN hooks: other players' avatars and bullets in this map, and the outbox of things this player did that
/// the rest of the session must hear about. Sockets stay in Net/ and Game1.Lan; the scene only sees messages.
/// </summary>
public sealed partial class WorldScene
{
    private bool _netGuest;

    /// <summary>True while a LAN session is running (host or guest): shots go to <see cref="NetOutbox"/>.</summary>
    public bool NetActive { get; set; }

    /// <summary>This machine's net id in the session (0 = host).</summary>
    public int NetId { get; set; }

    /// <summary>A guest does not own NPC health: its hits are reported to the host instead of dealt.</summary>
    public bool NetGuest
    {
        get => _netGuest;
        set
        {
            _netGuest = value;
            _combat.System.AppliesNpcDamage = !value;
        }
    }

    /// <summary>Everyone else in the session (all maps; only those on this map are drawn and hittable).</summary>
    public IReadOnlyCollection<RemotePlayer> RemotePlayers { get; set; } = Array.Empty<RemotePlayer>();

    /// <summary>Guest: officers whose siren lights are on, with their light phase (the host's police units aren't here).</summary>
    public IReadOnlyDictionary<string, float>? NetSirens { get; set; }

    /// <summary>Red/blue light phase for an officer with sirens on: the host's own unit, or a guest's replicated copy.</summary>
    private bool TrySirenPhase(Npc npc, out float phase)
    {
        if (_police?.GetUnit(npc.Id) is { StandingDown: false, SirenLights: true } unit)
        {
            phase = unit.LightPhase;
            return true;
        }

        phase = 0f;
        return NetSirens is not null && NetSirens.TryGetValue(npc.Id, out phase);
    }

    /// <summary>Drained by the game every frame and sent to the host (or broadcast by the host).</summary>
    public List<NetMessage> NetOutbox { get; } = new();

    /// <summary>Another player fired on this map: replay their bullets here.</summary>
    public void ReplayRemoteShot(ShotMessage shot)
    {
        if (!string.Equals(shot.MapId, _map.Id, StringComparison.OrdinalIgnoreCase))
            return;
        _combat.System.FireRemote(NetProtocol.SimIdFor(shot.NetId), shot.FootX, shot.FootY, shot.DirX, shot.DirY, shot.WeaponId, _map);
        if (_netGuest)
            return;
        // Host: the town hears the guest's gun exactly as it hears the host's.
        var loudnessScale = _weapons.TryGetValue(shot.WeaponId, out var w) ? w.LoudnessScale : 1f;
        var loudness = _combat.Config.AlertRadius * loudnessScale;
        _npcWorld.PushStimulus(new WorldStimulus(
            WorldStimulusKind.Gunshot,
            _map.Id,
            shot.FootX,
            shot.FootY - Player.BodyHeight / 2f,
            loudness,
            SourcePlayerId: NetProtocol.SimIdFor(shot.NetId),
            DirX: shot.DirX,
            DirY: shot.DirY));
    }

    /// <summary>Centre of the remote player with simulation id <paramref name="simId"/>, or the fallback.</summary>
    private (float X, float Y) RemoteCenter(int simId, float fallbackX, float fallbackY)
    {
        foreach (var rp in RemotePlayers)
        {
            if (rp.SimId == simId && rp.HasState)
                return (rp.X + Player.BodyWidth / 2f, rp.Y + Player.BodyHeight / 2f);
        }

        return (fallbackX, fallbackY);
    }

    /// <summary>Host: a guest's bullet struck <paramref name="npc"/>, which stands on this map.</summary>
    public void ApplyRemoteNpcHit(Npc npc, NpcHitMessage hit)
    {
        var zone = Enum.IsDefined(typeof(HitZone), hit.Zone) ? (HitZone)hit.Zone : HitZone.Torso;
        if (hit.Headshot)
            zone = HitZone.Head;
        _combat.System.ApplyNpcHit(npc, hit.Damage, hit.Knockback, hit.DirX, hit.DirY, hit.WeaponId,
            NetProtocol.SimIdFor(hit.NetId), zone, hit.SpriteX, hit.SpriteY, hit.Traveled);
    }

    /// <summary>Arena LAN: a hit on this player that the host confirmed. The wound and the limbs go on this body.</summary>
    public void ApplyConfirmedArenaHit(ConfirmedPlayerHit hit) => _combat.System.ApplyConfirmedPlayerHit(_player, hit);

    /// <summary>Guest: the host's snapshot says <paramref name="npc"/> just lost <paramref name="parts"/>.</summary>
    public void ShowNpcDismember(Npc npc, DismemberedParts parts)
    {
        if (!string.Equals(npc.MapId, _map.Id, StringComparison.OrdinalIgnoreCase))
            return;
        var (dirX, dirY, weaponId) = LastHitOn(npc.Id);
        _combat.System.ShowNpcDismember(npc, parts, dirX, dirY, weaponId);
    }

    // The last bullet seen striking each body (NPC id, or "sim" + a remote player's sim id), so limbs a snapshot
    // reports lost fly the way that bullet was going.
    private readonly Dictionary<string, (float DirX, float DirY, string WeaponId, long At)> _lastBodyHits =
        new(StringComparer.OrdinalIgnoreCase);
    private const long BodyHitMemoryMs = 1500;

    private void NoteBodyHit(in CombatEvent e)
    {
        if (!NetActive)
            return;
        string? key = e.Kind switch
        {
            CombatEventKind.NpcHit or CombatEventKind.NpcKilled when e.Npc is { } npc => npc.Id,
            CombatEventKind.RemotePlayerHit => "sim" + e.TileId,
            _ => null
        };
        if (key is not null)
            _lastBodyHits[key] = (e.DirX, e.DirY, e.WeaponId, Environment.TickCount64);
    }

    private (float DirX, float DirY, string WeaponId) LastHitOn(string key) =>
        _lastBodyHits.TryGetValue(key, out var h) && Environment.TickCount64 - h.At <= BodyHitMemoryMs
            ? (h.DirX, h.DirY, h.WeaponId)
            : (0f, 1f, "");

    /// <summary>Remote avatars on this map become bullet targets for this frame; limbs they lost fly off here.</summary>
    private void SyncRemoteBodies()
    {
        var bodies = _combat.System.RemoteBodies;
        bodies.Clear();
        foreach (var rp in RemotePlayers)
        {
            var (severed, died) = rp.TakeBodyNews();
            if (!OnThisMap(rp))
                continue;
            if (severed != DismemberedParts.None || died)
            {
                var (dirX, dirY, weaponId) = LastHitOn("sim" + rp.SimId);
                _combat.Fx.ShowRemoteBodyWound(RemoteBody(rp), severed, died, dirX, dirY, weaponId);
            }
            if (rp.State!.Health <= 0)
                continue;
            var facing = Enum.IsDefined(typeof(Facing), (int)rp.State!.Facing) ? (Facing)rp.State.Facing : Facing.South;
            bodies.Add(new RemoteBody(rp.SimId, rp.X + Player.BodyWidth / 2f, rp.Y + Player.BodyHeight, facing, rp.Damage));
        }
    }

    /// <summary>Called from <see cref="HandleCombatEvents"/> for each event this player caused.</summary>
    private void QueueNetEvent(in CombatEvent e)
    {
        if (!NetActive || !e.FromPlayer)
            return;
        switch (e.Kind)
        {
            case CombatEventKind.Shot:
            case CombatEventKind.MeleeSlash:
                NetOutbox.Add(new ShotMessage(
                    NetId, _map.Id,
                    _player.X + Player.BodyWidth / 2f, _player.Y + Player.BodyHeight,
                    e.DirX, e.DirY, e.WeaponId));
                break;
            case CombatEventKind.NpcHit when _netGuest && !e.PostMortem && e.Npc is { } npc:
                var knock = _weapons.TryGetValue(e.WeaponId, out var w) ? w.Knockback : 0f;
                NetOutbox.Add(new NpcHitMessage(NetId, npc.Id, e.Damage, knock, e.DirX, e.DirY, e.WeaponId,
                    e.HitZone == HitZone.Head, (byte)e.HitZone, e.SpriteHitX, e.SpriteHitY, e.Traveled));
                break;
        }
    }

    /// <summary>Guest: the host's militia decides; the request goes out and the Surrendered event comes back.</summary>
    private bool RequestGuestSurrender()
    {
        if (_police is null || !_police.GetState(_player.PlayerId).CanSurrender)
            return false;
        NetOutbox.Add(new PoliceRequestMessage(NetId, PoliceRequestKind.Surrender));
        return true;
    }

    private void ReportGuestDoor(World.Door door) =>
        NetOutbox.Add(new DoorUsedMessage(NetId, _map.Id, door.X, door.Y, door.Target, door.SpawnX, door.SpawnY));

    /// <summary>Guest died while wanted: drop the local copy now and tell the host to clear the real warrant.</summary>
    private void ReportGuestDied(Police.WantedState local)
    {
        local.Clear();
        NetOutbox.Add(new PoliceRequestMessage(NetId, PoliceRequestKind.Died));
    }

    private bool OnThisMap(RemotePlayer rp) =>
        rp.HasState && string.Equals(rp.MapId, _map.Id, StringComparison.OrdinalIgnoreCase);

    private void AddRemoteDrawables(List<(float SortY, Action Draw)> drawables, SpriteBatch spriteBatch)
    {
        foreach (var rp in RemotePlayers)
        {
            if (!OnThisMap(rp) || rp.State is not { } s)
            {
                _combat.Fx.ClearCorpse(rp.BodyId);
                continue;
            }

            var spriteId = RemoteSpriteId(rp);
            var x = rp.X;
            var y = rp.Y;
            var footX = x + Player.BodyWidth / 2f;
            var footY = y + Player.BodyHeight;
            if (!IsArenaRemoteShown(rp))
                continue;
            if (s.Health <= 0)
            {
                _combat.AddRemoteCorpse(drawables, spriteBatch, RemoteBody(rp));
                continue;
            }

            _combat.Fx.ClearCorpse(rp.BodyId);
            var facing = Enum.IsDefined(typeof(Facing), (int)s.Facing) ? (Facing)s.Facing : Facing.South;
            var (column, lift) = BodyFrames.Unpack(s.AnimFrame);
            var rpPose = MeleePose.FromNet(rp.Melee, facing, _meleeFx.Clock);
            var rpSortY = footY + (rpPose.Active ? MeleeSortBias(rpPose) : 0f);
            drawables.Add((rpSortY, () => DrawBody(
                spriteBatch, spriteId, x, y, Player.BodyWidth, Player.BodyHeight, facing, column, lift: lift, remote: rp,
                meleePose: rpPose.Active ? rpPose : null, meleeActorId: rp.MeleeKey)));
            if (s.GunDrawn && !string.IsNullOrEmpty(s.WeaponId) && !rpPose.Lying)
                _combat.AddRemoteGun(drawables, spriteBatch, s.WeaponId,
                    footX, footY, s.AimX, s.AimY);
        }
    }

    private string RemoteSpriteId(RemotePlayer rp)
    {
        if (ArenaMatch is { } m && m.IsHunter(m.FindPlayer(rp.NetId)))   // arena ids are net ids
            return ArenaMatchState.ManhuntHunterSpriteId;
        var spriteId = PlayerLookComposer.SpriteIdFor(rp.SimId);
        return _sprites.TryGetCharacter(spriteId, out _, out _) ? spriteId : "player";
    }

    private BodyRef RemoteBody(RemotePlayer rp) =>
        new(rp.BodyId, RemoteSpriteId(rp), rp.X + Player.BodyWidth / 2f, rp.Y + Player.BodyHeight, rp.Damage);

    /// <summary>LAN players lying dead on this map, for their blood pools.</summary>
    private IEnumerable<BodyRef> DeadRemoteBodies() =>
        RemotePlayers.Where(rp => OnThisMap(rp) && rp.State!.Health <= 0).Select(RemoteBody);

    private void DrawRemoteShadows(SpriteBatch spriteBatch, Microsoft.Xna.Framework.Color tint)
    {
        foreach (var rp in RemotePlayers)
        {
            if (OnThisMap(rp) && rp.State!.Health > 0 &&
                IsArenaRemoteShown(rp))
                DrawActorBlob(spriteBatch, rp.X, rp.Y, Player.BodyWidth, Player.BodyHeight, tint);
        }
    }
}
