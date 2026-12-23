using OpenSandbox2D.Arena;
using System.Net.Sockets;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Net;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Story;

namespace OpenSandbox2D;

/// <summary>
/// LAN co-op for free play (docs/lan.md). The host opens a running free-play game from the pause menu; guests
/// join from the title screen. The host owns NPCs, world time and NPC damage. Each machine owns its own player's
/// movement and health. Shots are broadcast and replayed everywhere on that map.
/// </summary>
public partial class Game1
{
    private NetHost? _netHost;
    private NetClient? _netClient;
    private bool _lanJoined;
    private LanDiscovery? _lanBrowse;
    private string? _lanStatus;
    private readonly Dictionary<int, RemotePlayer> _remotes = new();
    private readonly NpcSync _npcSync = new();
    private readonly List<ShotRequest> _lanNpcShots = new();
    private readonly List<PlayerObservation> _lanObs = new();
    private PlayerLookComposer _lookComposer = null!;
    private float _lanStateTimer;
    private float _lanNpcTimer;
    private float _lanClockTimer;

    /// <summary>A session is running and this machine is part of it.</summary>
    private bool LanActive => _netHost is not null || (_netClient is not null && _lanJoined);

    private bool IsLanHost => _netHost is not null;

    public bool IsLanGuest => _netClient is not null && _lanJoined;

    private int LocalNetId { get; set; }

    // ------------------------------------------------------------------ IFrontEndHost (LAN)
    public bool CanSave => !IsLanGuest;

    public bool CanHostLan => InGame && _mode == GameMode.FreePlay && !LanActive;

    public bool HostingLan => IsLanHost;

    public string? LanStatus => _lanStatus;

    public IReadOnlyList<LanSessionInfo> LanSessions => _lanBrowse?.Sessions ?? Array.Empty<LanSessionInfo>();

    public string? LanBrowseError => _lanBrowse?.Error;

    public void HostLan()
    {
        if (!CanHostLan)
            return;
        try
        {
            _netHost = NetHost.Start();
        }
        catch (SocketException ex)
        {
            _frontEnd.Flash("Can't open the game to LAN");
            _log.Error($"LAN host failed: {ex.SocketErrorCode} {ex.Message}");
            return;
        }

        LocalNetId = NetProtocol.HostNetId;
        var address = NetHost.LocalAddressHint();
        _log.Info($"LAN: hosting on {address}:{_netHost.Port}");
        _gameHud.Toast(new HudToast($"Open to LAN at {address}"));
        _frontEnd.Close();
    }

    public void StopHostingLan()
    {
        if (!IsLanHost)
            return;
        LeaveLan();
        _gameHud.Toast(new HudToast("LAN game closed"));
        _frontEnd.Close();
    }

    public void StartLanBrowse()
    {
        _lanBrowse ??= new LanDiscovery();
        if (_netClient is { Status: ClientStatus.Failed or ClientStatus.Closed })
            DropClient();
    }

    public void StopLanBrowse()
    {
        _lanBrowse?.Dispose();
        _lanBrowse = null;
        if (_netClient is not null && !_lanJoined)
            DropClient();
        _lanStatus = null;
    }

    public void JoinLan(string address, int port = NetProtocol.GamePort)
    {
        if (LanActive)
            LeaveLan();
        DropClient();
        _netClient = new NetClient(address, port, ToNetLook(_wardrobe.Look));
        _lanStatus = $"Connecting to {address}...";
        _log.Info($"LAN: joining {address}:{port}");
    }

    // ------------------------------------------------------------------ lifecycle
    private void InitLan(PlayerLookComposer composer)
    {
        _lookComposer = composer;
        _console.OnLan = OnConsoleLan;
    }

    /// <summary>Ends any session: closes sockets, forgets other players. Safe to call when none is running.</summary>
    private void LeaveLan()
    {
        _netHost?.Dispose();
        _netHost = null;
        DropClient();
        _remotes.Clear();
        _npcSync.Clear();
        _lanNpcShots.Clear();
        _throwLedger.Clear();
        LocalNetId = 0;
        _lanHostPolice = true;
        SyncPoliceEnabled();
        if (_scenes.Current is WorldScene world)
            WireLanWorld(world);
    }

    private void DropClient()
    {
        _netClient?.Dispose();
        _netClient = null;
        _lanJoined = false;
    }

    /// <summary>Once per frame, before the world updates (also while menus are open, so nobody times out).</summary>
    private void UpdateLan(float dt)
    {
        if (_netHost is not null)
            UpdateHost(dt);
        else if (_netClient is not null)
            UpdateGuest(dt);

        foreach (var rp in _remotes.Values)
        {
            rp.Update(dt);
            if (rp.LookDirty)
            {
                rp.LookDirty = false;
                _lookComposer.Apply(rp.SimId, FromNetLook(rp.Look));
            }
        }

        if (_scenes.Current is WorldScene world)
        {
            WireLanWorld(world);
            FlushOutbox(world);
        }
    }

    private void WireLanWorld(WorldScene world)
    {
        world.NetActive = LanActive;
        world.NetId = LocalNetId;
        world.NetGuest = IsLanGuest;
        world.RemotePlayers = _remotes.Values;
        world.NetSirens = IsLanGuest ? _npcSync.Sirens : null;
        WireThrowNet(world);
        if (!LanActive)
            world.NetOutbox.Clear();
    }

    private void FlushOutbox(WorldScene world)
    {
        foreach (var msg in world.NetOutbox)
        {
            if (_netHost is not null)
            {
                NoteHostThrowOutgoing(msg);
                _netHost.Broadcast(msg);
            }
            else
                _netClient?.Send(msg);
        }

        world.NetOutbox.Clear();
    }

    // ------------------------------------------------------------------ host
    private void UpdateHost(float dt)
    {
        var host = _netHost!;
        foreach (var ev in host.Poll())
        {
            switch (ev)
            {
                case GuestJoined j:
                    OnGuestJoined(j);
                    break;
                case GuestLeft l:
                    _remotes.Remove(l.NetId);
                    ClearGuestWarrant(l.NetId);
                    if (_arenaLobby.Leave(l.NetId))
                        BroadcastArenaLobbySnapshot();
                    host.Broadcast(new PlayerLeftMessage(l.NetId));
                    _gameHud.Toast(new HudToast($"{NetProtocol.PlayerLabel(l.NetId)} left"));
                    _log.Info($"LAN: guest {l.NetId} left ({l.Reason})");
                    break;
                case GuestMessage m:
                    OnGuestMessage(m.NetId, m.Message);
                    break;
            }
        }

        host.TickBeacon(dt, _clock.Day, _clock.Hour, PoliceEnabled);
        TickOffMapNpcConsciousness(dt);
        if (!host.GuestIds.Any())
            return;

        SendGuestWarrants(dt);
        TickThrowLedger();
        if (Tick(ref _lanStateTimer, dt, NetProtocol.PlayerStateInterval))
        {
            if (LocalState() is { } state)
                host.Broadcast(state);
            if (_scenes.Current is WorldScene mw && mw.CaptureMeleePoseSnapshot() is { } meleeSnap)
                host.Broadcast(meleeSnap);
            BroadcastOffMapNpcMelee(host);
        }
        if (Tick(ref _lanNpcTimer, dt, NetProtocol.NpcSnapshotInterval))
        {
            var allNpcs = _arenaBotNpcs.Count > 0 ? _npcWorld.All.Concat(_arenaBotNpcs) : _npcWorld.All;
            host.Broadcast(NpcSync.Capture(allNpcs, SirenOn));
        }
        if (Tick(ref _lanClockTimer, dt, NetProtocol.ClockInterval))
            host.Broadcast(new ClockMessage(_clock.Day, _clock.Hour, _calendar.Offset));
    }

    private void OnGuestJoined(GuestJoined j)
    {
        var host = _netHost!;
        var roster = new List<RosterEntry> { new(NetProtocol.HostNetId, ToNetLook(_wardrobe.Look)) };
        roster.AddRange(_remotes.Values.Select(r => new RosterEntry(r.NetId, r.Look)));
        host.Send(j.NetId, new WelcomeMessage(
            j.NetId, _clock.Day, _clock.Hour, FreeStartMap, FreeStartX, FreeStartY,
            _npcWorld.All.Where(n => n.IsDead).Select(n => n.Id).ToList(), roster, PoliceEnabled, _calendar.Offset));
        host.Send(j.NetId, NpcSync.Capture(_npcWorld.All, SirenOn));
        SendWeatherToGuest(j.NetId);
        SendMarketSnapshotTo(j.NetId);
        SendBusinessSnapshotTo(j.NetId);
        host.Broadcast(new PlayerJoinedMessage(j.NetId, j.Look), exceptNetId: j.NetId);
        _remotes[j.NetId] = new RemotePlayer(j.NetId, j.Look);
        _gameHud.Toast(new HudToast($"{NetProtocol.PlayerLabel(j.NetId)} joined"));
        _log.Info($"LAN: guest {j.NetId} joined");
    }

    private void OnGuestMessage(int netId, NetMessage message)
    {
        var host = _netHost!;
        var world = _scenes.Current as WorldScene;
        switch (message)
        {
            // A guest can only speak for itself: the net id is always the seat the message arrived on.
            case PlayerStateMessage s:
                s = s with { NetId = netId };
                if (_remotes.TryGetValue(netId, out var rp))
                    rp.Apply(s);
                host.Broadcast(s, exceptNetId: netId);
                break;
            case ShotMessage shot:
                shot = shot with { NetId = netId };
                world?.ReplayRemoteShot(shot);
                host.Broadcast(shot, exceptNetId: netId);
                ReportGuestShot(shot);
                break;
            case NpcHitMessage hit:
                ApplyGuestNpcHit(hit with { NetId = netId }, world);
                break;
            case PoliceRequestMessage req:
                OnGuestPoliceRequest(netId, req);
                break;
            case DoorUsedMessage door:
                OnGuestDoorUsed(netId, door);
                break;
            case PlayerLookMessage look:
                var normalized = look with { NetId = netId };
                if (_remotes.TryGetValue(netId, out var rpl))
                {
                    rpl.Look = normalized.Look;
                    rpl.LookDirty = true;
                }
                host.Broadcast(normalized, exceptNetId: netId);
                break;
            case MeleePoseSnapshotMessage mp:
                HandleGuestMeleePose(netId, mp, host);
                break;
            case MeleeActionMessage ma:
                HandleGuestMeleeAction(netId, ma, world, host);
                break;
            default:
                if (!HandleHostThrowNetMessage(netId, message, world) && !HandleHostMarketNetMessage(netId, message) &&
                    !HandleHostBusinessNetMessage(netId, message))
                    HandleHostArenaNetMessage(netId, message);
                break;
        }
    }

    private void ApplyGuestNpcHit(NpcHitMessage hit, WorldScene? world)
    {
        // Arena bots are not town NPCs: they belong to the match.
        if (ArenaMatchState.IsArenaBotId(hit.NpcId))
        {
            ApplyGuestArenaBotHit(hit with { Damage = Math.Max(0, hit.Damage) }, world);
            return;
        }

        if (_npcWorld.Find(hit.NpcId) is not { IsDead: false } npc || hit.Damage <= 0)
            return;
        var damage = Math.Min(hit.Damage, 300);   // a sanity cap above a critical sniper headshot
        hit = hit with { Damage = damage };
        if (world is not null && string.Equals(world.Map.Id, npc.MapId, StringComparison.OrdinalIgnoreCase))
        {
            world.ApplyRemoteNpcHit(npc, hit);   // knockback, blood and the usual NPC reaction
        }
        else
        {
            // The host is elsewhere: same damage rule, and the NPC still learns who shot it.
            var canKill = npc.CanBeKilled || _mode == GameMode.FreePlay;
            npc.Health.Damage(damage, minHealth: canKill ? 0 : 1);
            if (_remotes.TryGetValue(hit.NetId, out var shooter))
                _npcWorld.NotifyDirectHit(npc.Id, shooter.SimId, shooter.X, shooter.Y, npc.MapId);
        }

        ReportGuestNpcHit(hit.NetId, npc);
    }

    // ------------------------------------------------------------------ guest
    private void UpdateGuest(float dt)
    {
        var client = _netClient!;
        foreach (var msg in client.Poll())
        {
            OnHostMessage(msg);
            if (_netClient is null)
                return;   // rejected or left while handling
        }

        if (client.Status == ClientStatus.Failed)
        {
            _lanStatus = client.Error ?? "Could not connect.";
            DropClient();
            return;
        }

        if (client.Status == ClientStatus.Closed)
        {
            var wasJoined = _lanJoined;
            _log.Info($"LAN: connection closed ({client.Error})");
            DropClient();
            if (wasJoined)
            {
                ShowTitle();
                _frontEnd.Flash("Lost the connection to the host");
            }
            else
            {
                _lanStatus = client.Error ?? "The host closed the connection.";
            }

            return;
        }

        if (!_lanJoined)
            return;
        _npcSync.Update(_npcWorld.All, dt);
        if (_arenaBotNpcs.Count > 0)
            _arenaBotSync.Update(_arenaBotNpcs, dt);   // glide between the host's 10 Hz snapshots
        TickGuestPoliceTimers(dt);
        if (Tick(ref _lanStateTimer, dt, NetProtocol.PlayerStateInterval))
        {
            if (LocalState() is { } state)
                client.Send(state);
            if (_scenes.Current is WorldScene mw && mw.CaptureMeleePoseSnapshot() is { } meleeSnap)
                client.Send(meleeSnap);
        }
    }

    private void OnHostMessage(NetMessage message)
    {
        var world = _scenes.Current as WorldScene;
        switch (message)
        {
            case WelcomeMessage w:
                OnWelcome(w);
                break;
            case RejectMessage r:
                _lanStatus = r.Reason;
                DropClient();
                break;
            case PlayerJoinedMessage j when j.NetId != LocalNetId:
                _remotes[j.NetId] = new RemotePlayer(j.NetId, j.Look);
                _gameHud.Toast(new HudToast($"{NetProtocol.PlayerLabel(j.NetId)} joined"));
                break;
            case PlayerLeftMessage l:
                if (_remotes.Remove(l.NetId))
                    _gameHud.Toast(new HudToast($"{NetProtocol.PlayerLabel(l.NetId)} left"));
                break;
            case PlayerStateMessage s when s.NetId != LocalNetId:
                if (_remotes.TryGetValue(s.NetId, out var rp))
                    rp.Apply(s);
                break;
            case ShotMessage shot when shot.NetId != LocalNetId:
                world?.ReplayRemoteShot(shot);
                break;
            case NpcSnapshotMessage snap when _lanJoined:
            {
                // The host's Arena bots ride along in its NPC snapshot. They must never become town NPCs here
                // (that spawned a second, ghost copy of every bot); the match's own bot list follows them instead.
                var town = new List<NpcState>(snap.Npcs.Count);
                var bots = new List<NpcState>();
                foreach (var s in snap.Npcs)
                    (ArenaMatchState.IsArenaBotId(s.Id) ? bots : town).Add(s);
                _npcSync.Apply(bots.Count == 0 ? snap : new NpcSnapshotMessage(town), new NpcWorldRoster(_npcWorld), ShowGuestNpcDismember);
                if (_arenaBotNpcs.Count > 0 && bots.Count > 0)
                    ApplyArenaBotSnapshot(bots);
                break;
            }
            case NpcShotMessage ns when _lanJoined:
                _lanNpcShots.Add(new ShotRequest(ns.NpcId, ns.TargetX, ns.TargetY,
                    string.IsNullOrEmpty(ns.WeaponId) ? null : ns.WeaponId));
                NpcSync.AimAtShot(new NpcWorldRoster(_npcWorld), ns.NpcId, ns.TargetX, ns.TargetY);
                break;
            case WantedMessage wanted when _lanJoined:
                ApplyWantedMirror(wanted);
                break;
            case PoliceEventMessage pe when _lanJoined:
                OnHostPoliceEvent(pe);
                break;
            case SessionRulesMessage rules when _lanJoined:
                ApplyHostPoliceRule(rules.PoliceEnabled);
                break;
            case PlayerLookMessage look when look.NetId != LocalNetId:
                if (_remotes.TryGetValue(look.NetId, out var rpl))
                {
                    rpl.Look = look.Look;
                    rpl.LookDirty = true;
                }
                break;
            case ClockMessage c when _lanJoined:
                if (c.Day != _clock.Day || MathF.Abs(c.Hour - _clock.Hour) > 0.05f || c.CalendarOffset != _calendar.Offset)
                {
                    _clock.Restore(c.Day, c.Hour);
                    _calendar.SetOffset(c.CalendarOffset);
                    SyncSeasonStage();
                    SyncLightingFromClock();
                }
                break;
            case WeatherSnapshotMessage wx when _lanJoined:
                ApplyRemoteWeather(wx);
                break;
            case MeleePoseSnapshotMessage mp when _lanJoined && mp.SenderNetId != LocalNetId:
                ApplyRemotePlayerMeleePoses(mp);
                world?.ApplyNetMeleePoseSnapshot(mp);
                break;
            case MeleeActionMessage ma when _lanJoined && ma.SenderNetId != LocalNetId:
                world?.ApplyNetMeleeAction(ma, out _);
                break;
            default:
                if (_lanJoined && !HandleGuestThrowNetMessage(message, world) && !HandleGuestMarketNetMessage(message) &&
                    !HandleGuestBusinessNetMessage(message))
                    HandleGuestArenaNetMessage(message);
                break;
        }
    }

    /// <summary>Guest: the host's Arena bots, steered like any replicated NPC (position, pose, health, limbs).</summary>
    private void ApplyArenaBotSnapshot(List<NpcState> bots)
    {
        foreach (var s in bots)
        {
            var bot = _arenaBotNpcs.FirstOrDefault(n => string.Equals(n.Id, s.Id, StringComparison.OrdinalIgnoreCase));
            if (bot is null)
                continue;
            if (s.Spawn is not null && !string.IsNullOrEmpty(s.Spawn.WeaponId))
                bot.ArenaWeaponId = s.Spawn.WeaponId;
            if (s.Health > 0 && bot.IsDead)
            {
                bot.Health.SetMaxAndRevive(Math.Max(bot.Health.Max, s.Health));
                bot.BodyDamage.Reset();
                bot.X = s.X;   // a respawn is a jump, not a glide across the map
                bot.Y = s.Y;
            }
        }

        _arenaBotSync.Apply(new NpcSnapshotMessage(bots), new FixedNpcRoster(_arenaBotNpcs), ShowGuestNpcDismember);
    }

    /// <summary>Guest: limbs the host's NPC just lost fly off here too.</summary>
    private void ShowGuestNpcDismember(Npc npc, DismemberedParts parts) =>
        (_scenes.Current as WorldScene)?.ShowNpcDismember(npc, parts);

    /// <summary>The host let us in: start a fresh free-play session (nothing is saved) where the host's guests spawn.</summary>
    private void OnWelcome(WelcomeMessage w)
    {
        var client = _netClient;
        ResetSession(fresh: true);
        _netClient = client;   // ResetSession does not touch the link, but keep it explicit
        _mode = GameMode.FreePlay;
        _npcWorld.CastRespawnSeconds = NpcWorld.DefaultCastRespawnSeconds;
        _saveStore.ClearSession();
        _clock.Restore(w.Day, w.Hour);
        _calendar.SetOffset(w.CalendarOffset);
        SyncSeasonStage();
        foreach (var id in w.DeadNpcs)
        {
            if (_npcWorld.Find(id) is { } npc)
                npc.Health.Damage(npc.Health.Max);
        }

        _npcWorld.SnapToSchedules(_clock.Hour);
        LocalNetId = w.NetId;
        _lanJoined = true;
        _lanHostPolice = w.PoliceEnabled;
        SyncPoliceEnabled();
        _remotes.Clear();
        foreach (var e in w.Roster.Where(e => e.NetId != w.NetId))
            _remotes[e.NetId] = new RemotePlayer(e.NetId, e.Look);

        StopLanBrowse();
        if (!EnterWorld(w.MapId, w.SpawnTileX, w.SpawnTileY))
        {
            LeaveLan();
            return;
        }

        _activeSlot = null;
        _playSeconds = 0;
        _playSecondsAtSave = _playSeconds;   // nothing to lose: guests never save
        _gameHud.Toast(new HudToast(w.PoliceEnabled
            ? $"Joined as {NetProtocol.PlayerLabel(w.NetId)}"
            : $"Joined as {NetProtocol.PlayerLabel(w.NetId)} (police off)"));
        _log.Info($"LAN: joined as {w.NetId} on {w.MapId} (police={(w.PoliceEnabled ? "on" : "off")})");
    }

    // ------------------------------------------------------------------ per-frame hooks used by Update
    /// <summary>NPC gunfire this frame: the host's own AI (also sent to guests), or what the host sent a guest.</summary>
    private IReadOnlyList<ShotRequest> TakeNpcShots()
    {
        if (IsLanGuest)
        {
            var replay = _lanNpcShots.ToList();
            _lanNpcShots.Clear();
            return replay;
        }

        var shots = _npcWorld.DrainPendingShots();
        if (_netHost is not null)
        {
            foreach (var s in shots)
                _netHost.Broadcast(new NpcShotMessage(s.NpcId, s.TargetX, s.TargetY, s.WeaponId ?? ""));
        }

        return shots;
    }

    /// <summary>Host: guests are players too, so the town's NPCs can see and react to them.</summary>
    private IReadOnlyList<PlayerObservation> WithRemoteObservations(IReadOnlyList<PlayerObservation> local)
    {
        if (!IsLanHost || _remotes.Count == 0)
            return local;
        _lanObs.Clear();
        _lanObs.AddRange(local);
        foreach (var rp in _remotes.Values)
        {
            if (rp.State is not { Health: > 0 } s)
                continue;
            _lanObs.Add(new PlayerObservation(
                PlayerId: rp.SimId,
                MapId: s.MapId,
                X: rp.X,
                Y: rp.Y,
                Facing: Enum.IsDefined(typeof(Facing), (int)s.Facing) ? (Facing)s.Facing : Facing.South,
                GunDrawn: s.GunDrawn,
                AimX: s.AimX,
                AimY: s.AimY,
                TalkingToNpcId: string.IsNullOrEmpty(s.TalkingToNpcId) ? null : s.TalkingToNpcId,
                WeaponEquipped: !string.IsNullOrEmpty(s.WeaponId),
                IsUnconscious: rp.IsUnconscious,

                HealthRatio: Math.Clamp(s.Health / (float)Player.DefaultMaxHealth, 0f, 1f),
                WeaponId: string.IsNullOrEmpty(s.WeaponId) ? null : s.WeaponId));
        }

        return _lanObs;
    }

    private PlayerStateMessage? LocalState()
    {
        if (_scenes.Current is not WorldScene world)
            return null;
        var p = world.Player;
        var combat = world.Combat;
        return new PlayerStateMessage(
            LocalNetId,
            world.Map.Id,
            p.X,
            p.Y,
            (byte)p.Anim.Facing,
            p.Anim.Packed,
            p.IsMoving,
            combat.GunDrawn && combat.HasAim,
            world.EquippedWeaponId ?? "",
            combat.AimX,
            combat.AimY,
            p.Health.Current,
            _dialogue.IsActive ? _talkingNpcId ?? "" : "",
            (byte)p.BodyDamage.Severed);
    }

    private static bool Tick(ref float timer, float dt, float interval)
    {
        timer -= dt;
        if (timer > 0f)
            return false;
        timer += interval;
        if (timer < 0f)
            timer = interval;
        return true;
    }

    private static NetLook ToNetLook(PlayerAppearance a) => new(a.Haircut, a.HairColor, a.Outfit, a.Skin, a.Headgear);

    private static PlayerAppearance FromNetLook(NetLook l) => new(l.Haircut, l.HairColor, l.Outfit, l.Skin,
        string.IsNullOrWhiteSpace(l.Headgear) ? "none" : l.Headgear);

    private void HandleGuestMeleePose(int netId, MeleePoseSnapshotMessage mp, NetHost host)
    {
        var expectedKey = $"p:{netId}";
        var ownEntries = new List<MeleePoseNet>(1);
        for (var i = 0; i < mp.Entries.Count; i++)
        {
            if (string.Equals(mp.Entries[i].ActorKey, expectedKey, StringComparison.OrdinalIgnoreCase))
                ownEntries.Add(mp.Entries[i]);
        }

        if (ownEntries.Count == 0)
            return;

        var normalized = new MeleePoseSnapshotMessage(netId, mp.MapId, ownEntries);
        ApplyRemotePlayerMeleePoses(normalized);
        host.Broadcast(normalized, exceptNetId: netId);
    }

    private void ApplyRemotePlayerMeleePoses(MeleePoseSnapshotMessage mp)
    {
        for (var i = 0; i < mp.Entries.Count; i++)
        {
            var e = mp.Entries[i];
            if (!e.ActorKey.StartsWith("p:", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!int.TryParse(e.ActorKey[2..], out var id) || !_remotes.TryGetValue(id, out var rp))
                continue;
            rp.Melee = e.State;
            rp.Consciousness.Set(
                e.State.DazeFraction * _meleeConfig.Daze.Max,
                e.State.IsUnconscious ? 5f : 0f,
                e.State.IsGroggy ? 3f : 0f);
        }
    }

    private void HandleGuestMeleeAction(int netId, MeleeActionMessage ma, WorldScene? world, NetHost host)
    {
        // A guest can only initiate melee as themselves
        var normalized = ma with { SenderNetId = netId, AttackerKey = $"p:{netId}" };

        if (world is not null && string.Equals(world.Map.Id, normalized.MapId, StringComparison.OrdinalIgnoreCase))
        {
            if (world.ApplyNetMeleeAction(normalized, out var hitNpc) && hitNpc is not null &&
                normalized.Kind is MeleeActionKind.Hit or MeleeActionKind.Grabbed or MeleeActionKind.Thrown)
            {
                ReportGuestMeleeHit(netId, hitNpc);
            }
        }
        else if (normalized.TargetKey.StartsWith("n:", StringComparison.OrdinalIgnoreCase))
        {
            // Guest hit an NPC on a map the host is not currently viewing: apply authoritatively here
            var npcId = normalized.TargetKey[2..];
            if (_npcWorld.Find(npcId) is { IsDead: false } npc)
            {
                if (normalized.Kind is MeleeActionKind.Hit or MeleeActionKind.Thrown)
                {
                    var dmg = Math.Clamp(normalized.Damage, 0, 25);
                    if (dmg > 0)
                        npc.Health.Damage(dmg, minHealth: _meleeConfig.Lethal ? 0 : 1);
                    var daze = Math.Clamp(normalized.Daze, 0f, 120f);
                    if (daze > 0f)
                        npc.Consciousness.AddDaze(daze, _meleeConfig.Daze);
                }

                if (normalized.Kind is MeleeActionKind.Hit or MeleeActionKind.Grabbed or MeleeActionKind.Thrown)
                {
                    if (_remotes.TryGetValue(netId, out var attacker))
                        _npcWorld.NotifyMeleeHit(npc.Id, attacker.SimId, attacker.X, attacker.Y, npc.MapId, attackerArmed: false);
                    ReportGuestMeleeHit(netId, npc);
                }
            }
        }

        host.Broadcast(normalized, exceptNetId: netId);
    }

    private void TickOffMapNpcConsciousness(float dt)
    {
        var hostMap = (_scenes.Current as WorldScene)?.Map.Id;
        foreach (var npc in _npcWorld.All)
        {
            if (npc.IsDead || string.Equals(npc.MapId, hostMap, StringComparison.OrdinalIgnoreCase))
                continue;
            if (npc.IsUnconscious || npc.Consciousness.IsGroggy || npc.Consciousness.Daze > 0f)
                npc.Consciousness.Tick(dt, _meleeConfig.Daze);
        }
    }

    private void BroadcastOffMapNpcMelee(NetHost host)
    {
        var hostMap = (_scenes.Current as WorldScene)?.Map.Id;
        Dictionary<string, List<MeleePoseNet>>? byMap = null;
        foreach (var npc in _npcWorld.All)
        {
            if (npc.IsDead || string.Equals(npc.MapId, hostMap, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!npc.IsUnconscious && !npc.Consciousness.IsGroggy && npc.Consciousness.Daze <= 0.5f)
                continue;
            byMap ??= new Dictionary<string, List<MeleePoseNet>>(StringComparer.OrdinalIgnoreCase);
            if (!byMap.TryGetValue(npc.MapId, out var list))
            {
                list = new List<MeleePoseNet>();
                byMap[npc.MapId] = list;
            }

            var st = NetMeleeState.Capture(
                new Combat.Melee.MeleeFighter { State = npc.IsUnconscious ? Combat.Melee.FighterState.Unconscious : Combat.Melee.FighterState.Idle },
                npc.Consciousness,
                _meleeConfig.Daze);
            list.Add(new MeleePoseNet("n:" + npc.Id, st));
        }

        if (byMap is null)
            return;
        foreach (var kv in byMap)
            host.Broadcast(new MeleePoseSnapshotMessage(LocalNetId, kv.Key, kv.Value));
    }

    private void BroadcastLocalLook()
    {
        if (!LanActive)
            return;
        var msg = new PlayerLookMessage(LocalNetId, ToNetLook(_wardrobe.Look));
        if (_netHost is not null)
            _netHost.Broadcast(msg);
        else
            _netClient?.Send(msg);
    }

    private string OnConsoleLan(string[] args)
    {
        switch (args.FirstOrDefault())
        {
            case "host":
                if (!CanHostLan)
                    return "lan host: needs a free-play game in progress and no session running";
                HostLan();
                return IsLanHost ? $"hosting on {NetHost.LocalAddressHint()}:{NetProtocol.GamePort}" : "lan host failed (see log)";
            case "join" when args.Length >= 2:
                JoinLan(args[1], args.Length >= 3 && int.TryParse(args[2], out var port) ? port : NetProtocol.GamePort);
                return $"joining {args[1]}...";
            case "leave":
                if (!LanActive && _netClient is null)
                    return "no LAN session";
                if (IsLanGuest)
                    ShowTitle();
                else
                    LeaveLan();
                return "left the LAN session";
            case "status":
                return IsLanHost ? $"host, {_netHost!.PlayerCount} player(s)"
                    : IsLanGuest ? $"guest {LocalNetId}, {_remotes.Count} other player(s)"
                    : _lanStatus ?? "no LAN session";
            default:
                return "usage: lan host | lan join <address> [port] | lan leave | lan status";
        }
    }
}
