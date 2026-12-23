using OpenSandbox2D.Arena;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Net;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Ui;
using OpenSandbox2D.Ui.Arena;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D;

/// <summary>
/// Malaya Sportivnaya Arena coordinator: walk-in lobby, saved 5-slot loadouts,
/// battleground match lifecycle (TDM / FFA / Gun Game), bot fighters, tactical radar,
/// killstreaks, arcade medals, Sandbox Prize Purse, and LAN multiplayer sync.
/// </summary>
public partial class Game1
{
    public const string ArenaLobbyMapId = "interior_arena_lobby";
    private const int ArenaLobbyX = 14, ArenaLobbyY = 14;

    private ArenaCatalog _arenaCatalog = null!;
    private LookCatalog _lookCatalog = null!;
    private LoadoutProfile _arenaLoadouts = new();
    private readonly ArenaLobbyState _arenaLobby = new();
    private readonly ArenaBotBrain _arenaBotBrain = new();

    private LoadoutScreen _loadoutScreen = null!;
    private ArenaLobbyScreen _arenaLobbyScreen = null!;
    private ArenaHudView _arenaHudView = null!;
    private ArenaRadarView _arenaRadarView = null!;
    private ArenaMedalView _arenaMedalView = null!;

    private ArenaMatchState? _arenaMatch;
    private readonly List<Npc> _arenaBotNpcs = new();
    private PlayerAppearance? _arenaSavedLook;
    private bool _inArenaLobbyMap;
    private bool _reopenLobbyAfterLoadout;
    private float _arenaNetSnapTimer;
    private int _arenaMatchSeed = 101;

    /// <summary>Guest: steers the Arena bots toward the host's snapshots (they are not town NPCs).</summary>
    private readonly NpcSync _arenaBotSync = new();
    /// <summary>Host: guests seen on the battleground this match (one who then walks off has left it).</summary>
    private readonly HashSet<int> _arenaFieldSeen = new();
    private float _arenaMatchAge;
    private int _guestCountdownShown;

    /// <summary>A guest that never reaches the battleground in this long is counted out of the match.</summary>
    private const float ArenaArrivalGraceSeconds = 15f;

    private bool IsArenaModalOpen => _loadoutScreen is { IsOpen: true } || _arenaLobbyScreen is { IsOpen: true };
    private bool IsArenaMatchRunning => _arenaMatch is not null;

    /// <summary>Overrides time-of-day lighting during an Arena match for Day / Dusk / Night Floodlights / Flashlight / Manhunt.</summary>
    private float? ArenaLightingHourOverride =>
        _arenaMatch is not null
            ? ArenaMatchConfig.LightingHour(_arenaMatch.Config.UsesBlackoutDarkness ? ArenaLightingPreset.Flashlight : _arenaMatch.Config.Lighting)
            : null;

    private void InitArena(LookCatalog looks, PlayerLookComposer composer)
    {
        _lookCatalog = looks;
        _arenaCatalog = ArenaCatalog.LoadFromDataDir(_dataDir);
        _arenaBotBrain.NeuralPolicy = ArenaNeuralPolicy.TryLoadFromFile(Path.Combine(_dataDir, "arena_neural_policy.json"));
        _arenaLoadouts = LoadoutStore.LoadOrDefault(LoadoutStore.PathFor(_savesDir), 0, _weapons, looks);

        _loadoutScreen = new LoadoutScreen(_uiPainter, _weapons, looks, composer);
        _arenaLobbyScreen = new ArenaLobbyScreen(_uiPainter, _arenaCatalog, LookupMap);
        _arenaHudView = new ArenaHudView(_uiPainter, _weapons, _arenaCatalog);
        _arenaRadarView = new ArenaRadarView(_uiPainter);
        _arenaMedalView = new ArenaMedalView(_uiPainter);

        _events.Subscribe<ArenaSpotRequest>(OnArenaSpot);
        Window.TextInput += (_, e) =>
        {
            if (_loadoutScreen is { IsRenaming: true })
                _loadoutScreen.HandleTextChar(e.Character);
        };
    }

    private void WireArena(WorldScene world)
    {
        bool isLobby = string.Equals(world.Map.Id, ArenaLobbyMapId, StringComparison.OrdinalIgnoreCase);
        bool isBattleground = _arenaCatalog.IsBattlegroundMap(world.Map.Id);

        if (isLobby)
        {
            world.ArenaSpots = () => new[]
            {
                new WorldSpot("armory_bench", 5.5f, 5.2f, 2.2f, "Armory Loadouts"),
                new WorldSpot("match_desk", 14.0f, 5.2f, 2.4f, "Match Control Desk")
            };

            if (!_inArenaLobbyMap)
            {
                _inArenaLobbyMap = true;
                JoinLocalArenaLobby();
            }
        }
        else
        {
            world.ArenaSpots = null;
            if (_inArenaLobbyMap && !isBattleground)
            {
                _inArenaLobbyMap = false;
                LeaveLocalArenaLobby();
            }
        }

        if (isBattleground && _arenaMatch is not null)
            AttachArenaMatchToScene(world);
    }

    private string LocalArenaName => LanActive ? NetProtocol.PlayerLabel(LocalNetId) : "Player";
    private int LocalArenaSimId => IsLanGuest ? LocalNetId : 0;

    private void JoinLocalArenaLobby()
    {
        var active = _arenaLoadouts.Active;
        if (IsLanGuest)
        {
            SendArenaLobbyAction(ArenaLobbyActionKind.Join, 0);
            return;
        }

        _arenaLobby.JoinOrUpdate(LocalArenaSimId, LocalArenaName, active, _arenaLoadouts.ActiveIndex, _wardrobe.Look);
        BroadcastArenaLobbySnapshot();
    }

    private void LeaveLocalArenaLobby()
    {
        if (IsLanGuest)
        {
            SendArenaLobbyAction(ArenaLobbyActionKind.Leave, 0);
            return;
        }

        _arenaLobby.Leave(LocalArenaSimId);
        BroadcastArenaLobbySnapshot();
    }

    private void OnArenaSpot(ArenaSpotRequest req)
    {
        if (IsArenaModalOpen || _wardrobe.IsOpen || _dialogue.IsActive || _cutscene.Active)
            return;

        if (_gameHud.IsBagOpen)
            DropFromBag(_gameHud.CloseBag());

        _sfx?.Play(WorldSfx.UiOpen, 0.8f);
        if (req.SpotId == "armory_bench")
        {
            _reopenLobbyAfterLoadout = false;
            _loadoutScreen.Open(_arenaLoadouts, _wardrobe.Look);
        }
        else if (req.SpotId == "match_desk")
        {
            // Ensure local player is in the lobby roster when interacting with the desk
            if (!IsLanGuest && _arenaLobby.Find(LocalArenaSimId) is null)
                JoinLocalArenaLobby();
            _arenaLobbyScreen.Open();
        }
    }

    // ------------------------------------------------------------------ Modal & Match Update

    private bool UpdateArenaModals(float dt, in PlayerIntent intent)
    {
        if (_loadoutScreen.IsOpen)
        {
            _loadoutScreen.Tick(dt);
            var ev = _loadoutScreen.Handle(UiInput.From(intent));
            if (ev == LoadoutEvent.Changed)
                _sfx?.Play(WorldSfx.UiMove, 0.5f);
            else if (ev == LoadoutEvent.Saved)
            {
                _arenaLoadouts = _loadoutScreen.WorkingProfile;
                try { LoadoutStore.Save(LoadoutStore.PathFor(_savesDir), 0, _arenaLoadouts); }
                catch (IOException ex) { _log.Error($"Loadouts: save failed ({ex.Message})"); }
                _sfx?.Play(WorldSfx.UiClick, 0.8f);

                ApplyActiveLoadoutUpdate();
                if (_reopenLobbyAfterLoadout)
                {
                    _reopenLobbyAfterLoadout = false;
                    _arenaLobbyScreen.Open();
                }
            }
            else if (ev == LoadoutEvent.Closed)
            {
                _sfx?.Play(WorldSfx.UiClose, 0.7f);
                if (_reopenLobbyAfterLoadout)
                {
                    _reopenLobbyAfterLoadout = false;
                    _arenaLobbyScreen.Open();
                }
            }
            return true;
        }

        if (_arenaLobbyScreen.IsOpen)
        {
            bool canEdit = !IsLanGuest;
            var ev = _arenaLobbyScreen.Handle(UiInput.From(intent), _arenaLobby, LocalArenaSimId, canEdit);
            switch (ev.Kind)
            {
                case ArenaLobbyEventKind.ConfigChanged when ev.NewConfig is not null && canEdit:
                    _arenaLobby.Config = ev.NewConfig;
                    _sfx?.Play(WorldSfx.UiMove, 0.5f);
                    BroadcastArenaLobbySnapshot();
                    break;
                case ArenaLobbyEventKind.TeamToggled:
                    _sfx?.Play(WorldSfx.UiMove, 0.6f);
                    if (IsLanGuest)
                        SendArenaLobbyAction(ArenaLobbyActionKind.ToggleTeam, 0);
                    else if (_arenaLobby.Find(LocalArenaSimId) is { } m)
                    {
                        _arenaLobby.SetTeam(LocalArenaSimId, m.Team == ArenaTeam.Alpha ? ArenaTeam.Bravo : ArenaTeam.Alpha);
                        BroadcastArenaLobbySnapshot();
                    }
                    break;
                case ArenaLobbyEventKind.ReadyToggled:
                    _sfx?.Play(WorldSfx.UiClick, 0.6f);
                    if (IsLanGuest)
                        SendArenaLobbyAction(ArenaLobbyActionKind.ToggleReady, 0);
                    else if (_arenaLobby.Find(LocalArenaSimId) is { } m)
                    {
                        _arenaLobby.SetReady(LocalArenaSimId, !m.Ready);
                        BroadcastArenaLobbySnapshot();
                    }
                    break;
                case ArenaLobbyEventKind.OpenLoadout:
                    _arenaLobbyScreen.Close();
                    _reopenLobbyAfterLoadout = true;
                    _loadoutScreen.Open(_arenaLoadouts, _wardrobe.Look);
                    break;
                case ArenaLobbyEventKind.StartMatch when canEdit && _arenaLobby.CanStart:
                    _arenaLobbyScreen.Close();
                    StartArenaMatchAsHost();
                    break;
                case ArenaLobbyEventKind.Closed:
                    _sfx?.Play(WorldSfx.UiClose, 0.7f);
                    break;
            }
            return true;
        }

        return false;
    }

    private void ApplyActiveLoadoutUpdate()
    {
        var active = _arenaLoadouts.Active;
        if (IsLanGuest)
        {
            SendArenaLobbyAction(ArenaLobbyActionKind.UpdateLoadout, (byte)_arenaLoadouts.ActiveIndex);
        }
        else if (_arenaLobby.Find(LocalArenaSimId) is not null)
        {
            _arenaLobby.SetLoadout(LocalArenaSimId, active, _arenaLoadouts.ActiveIndex);
            BroadcastArenaLobbySnapshot();
        }

        if (_arenaMatch is not null && _arenaSavedLook is not null)
        {
            var uniform = LoadoutCatalog.ApplyLookOverride(_arenaSavedLook, active, _lookCatalog);
            if (uniform != _wardrobe.Look)
            {
                _wardrobe.SetLook(uniform);
                BroadcastLocalLook();
            }
        }

        if (_arenaMatch is not null && _arenaMatch.FindPlayer(LocalArenaSimId) is { } local)
        {
            local.Loadout = active;
            if (_scenes.Current is WorldScene world && local.Alive &&
                _arenaMatch.Config.Mode is not (ArenaModeKind.GunGame or ArenaModeKind.Manhunt))
                world.EquipArenaWeapon(_arenaMatch.ActiveWeaponIdFor(local));
        }
    }

    private void UpdateArenaMatch(float dt, in PlayerIntent intent)
    {
        if (_arenaMatch is null || _scenes.Current is not WorldScene world)
            return;

        _arenaRadarView.Tick(dt);
        _arenaHudView.Tick(dt);

        if (_arenaMatch.Phase == ArenaMatchPhase.PostMatch)
        {
            ReportArenaResult(_arenaMatch);
            TickArenaRecording(dt, intent, world);
            if (!_arenaMatch.LocalPayoutClaimed && _arenaMatch.LocalPayout.Total > 0)
            {
                _arenaMatch.LocalPayoutClaimed = true;
                _wallet.Add(_arenaMatch.LocalPayout.Total);
                _gameHud.Toast(new HudToast($"Arena Prize Purse: +${_arenaMatch.LocalPayout.Total}"));
            }

            _arenaMatch.Step(dt, world.Map);
            UpdateRoyale(dt, world, intent);
            bool clickedReturn = _arenaHudView.HandlePostMatchInput(UiInput.From(intent), _arenaMatch);
            if (!IsLanGuest && (clickedReturn || _arenaMatch.PhaseTimer <= 0f))
                ReturnFromArenaMatch();
            else if (IsLanGuest && clickedReturn)
                ReturnFromArenaMatch();
            return;
        }

        // Sync local player's position & HP with the match combatant
        var local = _arenaMatch.FindPlayer(LocalArenaSimId);
        if (local is not null)
        {
            local.X = world.Player.X + Player.BodyWidth * 0.5f;
            local.Y = world.Player.Y + Player.BodyHeight;
            local.SyncBody(world.Player.BodyDamage);
            // Bullets land on the world body; carry that damage into the match before it steps.
            // (A LAN guest's vitals come from the host snapshot instead.)
            if (local.Alive && !IsLanGuest)
                ArenaVitalsSync.PullDamage(local, world.Player.Health.Current, worldArmor: null);
        }

        _arenaMatchAge += dt;
        SyncRemoteArenaPlayers(world.Map.Id);

        // Host / Solo runs bot AI and authoritative match stepping
        if (!IsLanGuest)
        {
            _arenaBotBrain.StepAll(dt, world.Map, _arenaMatch, _arenaCatalog.Bots, _weapons, _arenaBotNpcs, world.ArenaCombat);
            foreach (var npc in _arenaBotNpcs)
            {
                if (_arenaMatch.FindBot(npc.Id) is { } bc && bc.Alive)
                    ArenaVitalsSync.PullDamage(bc, npc.Health.Current, npc.ArenaArmorHp);
            }

            _arenaMatch.Step(dt, world.Map);
            RecordArenaEvents();
            PushArenaRegen(world, local);
            ProcessArenaMatchEvents(world);

            if (IsLanHost && Tick(ref _arenaNetSnapTimer, dt, 0.20f))
                BroadcastArenaMatchSnapshot();
        }
        else
        {
            // Guest ticks local medal popups, radar fade, and kill feed decay cleanly
            _arenaMatch.StepPresentation(dt);
            _arenaMatch.Radar.Step(
                dt,
                local is not null && _arenaMatch.Streaks.HasUavFor(local.Key, local.Team, _arenaMatch.Config.IsTeamMode),
                local?.Key ?? "",
                local?.Team ?? ArenaTeam.None,
                _arenaMatch.Config.IsTeamMode,
                _arenaMatch.Combatants);
            // Warning rings and UAV timers run here; the host sends where each mortar shell really lands.
            _ = _arenaMatch.Streaks.Step(dt);
            RecordArenaEvents();
            _arenaMatch.ClearEvents();
        }

        UpdateRoyale(dt, world, intent);
        TickArenaRecording(dt, intent, world);
    }

    /// <summary>
    /// Other players' combatants follow their avatars (radar, bot targeting, killer cam). Arena ids are LAN net
    /// ids. Host: a guest who disconnects, walks off the battleground or never arrives is counted out.
    /// </summary>
    private void SyncRemoteArenaPlayers(string battlegroundMapId)
    {
        if (_arenaMatch is null)
            return;

        // Guest: bot fighters move by the host's snapshots; keep their combatants (radar, UAV, killer cam) on them.
        if (IsLanGuest)
        {
            foreach (var npc in _arenaBotNpcs)
            {
                if (_arenaMatch.FindBot(npc.Id) is { } bc)
                {
                    bc.X = npc.X + Npc.BodyWidth * 0.5f;
                    bc.Y = npc.Y + Npc.BodyHeight;
                }
            }
        }

        bool departed = false;
        foreach (var c in _arenaMatch.Combatants)
        {
            if (c.IsBot || c.Departed || c.SimId == LocalArenaSimId)
                continue;
            _remotes.TryGetValue(c.SimId, out var rp);
            bool onField = rp is { HasState: true } &&
                           string.Equals(rp.MapId, battlegroundMapId, StringComparison.OrdinalIgnoreCase);
            if (onField)
            {
                _arenaFieldSeen.Add(c.SimId);
                c.X = rp!.X + Player.BodyWidth * 0.5f;
                c.Y = rp.Y + Player.BodyHeight;
                continue;
            }

            if (IsLanHost && (rp is null || _arenaFieldSeen.Contains(c.SimId) || _arenaMatchAge > ArenaArrivalGraceSeconds))
            {
                _log.Info($"Arena: {c.Name} left the match");
                departed |= _arenaMatch.MarkDeparted(c.Key);
            }
        }

        if (departed)
            BroadcastArenaMatchSnapshot();
    }

    /// <summary>After the match steps: regen and streak armor flow back onto the world bodies.</summary>
    private void PushArenaRegen(WorldScene world, ArenaCombatant? local)
    {
        if (_arenaMatch is null) return;
        // A dead body is skipped: a respawn revives it and resets the sync point.
        if (local is { Alive: true } && !world.Player.Health.IsDead)
        {
            world.Player.Health.Heal(ArenaVitalsSync.RegenOwed(local, world.Player.Health.Current));
            ArenaVitalsSync.MarkSynced(local, world.Player.Health.Current, worldArmor: null);
        }
        foreach (var npc in _arenaBotNpcs)
        {
            if (_arenaMatch.FindBot(npc.Id) is not { Alive: true } bc || npc.IsDead)
                continue;
            npc.Health.Heal(ArenaVitalsSync.RegenOwed(bc, npc.Health.Current));
            npc.ArenaArmorHp = bc.ArmorHp;
            ArenaVitalsSync.MarkSynced(bc, npc.Health.Current, npc.ArenaArmorHp);
        }
    }

    private void ProcessArenaMatchEvents(WorldScene world)
    {
        if (_arenaMatch is null) return;
        foreach (var ev in _arenaMatch.Events)
        {
            switch (ev.Kind)
            {
                case ArenaMatchEventKind.CountdownTick:
                    _sfx?.Play("arena_countdown", 0.85f);
                    break;
                case ArenaMatchEventKind.MatchStarted:
                    _sfx?.Play("arena_start", 0.95f);
                    break;
                case ArenaMatchEventKind.CombatantKilled:
                    if (IsLanHost)
                    {
                        var kv = _arenaMatch.Find(ev.TargetKey);
                        _netHost!.Broadcast(new ArenaKillNoticeMessage(
                            ev.ActorKey, ev.TargetKey, ev.Detail, ev.Value != 0, false,
                            kv?.KillerHealthAtKill ?? -1, kv?.KillerArmorAtKill ?? -1, kv?.KillerMaxHealthAtKill ?? -1,
                            kv?.Royale?.Placement ?? 0));
                        BroadcastArenaMatchSnapshot();
                    }
                    OnRoyaleKill(ev.ActorKey, ev.TargetKey);
                    break;
                case ArenaMatchEventKind.CombatantRespawned:
                    HandleCombatantRespawn(world, ev.ActorKey, ev.X, ev.Y);
                    break;
                case ArenaMatchEventKind.GunGameTierChanged:
                    if (_arenaMatch.Find(ev.ActorKey) is { } tc && !tc.IsBot && tc.SimId == LocalArenaSimId)
                    {
                        if (!string.IsNullOrEmpty(ev.Detail))
                            world.EquipArenaWeapon(ev.Detail);
                        _sfx?.Play("arena_tier_up", 0.85f);
                    }
                    break;
                case ArenaMatchEventKind.StreakEarned:
                    if (_arenaMatch.Find(ev.ActorKey) is { } sc && !sc.IsBot && sc.SimId == LocalArenaSimId)
                        _sfx?.Play("arena_medal", 0.90f);
                    break;
                case ArenaMatchEventKind.StreakActivated:
                    PlayStreakSfx((ArenaStreakKind)ev.Value);
                    if (IsLanHost)
                    {
                        var caller = _arenaMatch.Find(ev.ActorKey);
                        _netHost!.Broadcast(new ArenaStreakCallMessage(
                            caller is { IsBot: false } ? caller.SimId : -1, (byte)ev.Value, ev.X, ev.Y, ev.ActorKey));
                    }
                    break;
                case ArenaMatchEventKind.MortarImpact:
                {
                    var owner = _arenaMatch.Find(ev.ActorKey);
                    // The blast runs in world ids: a guest's shell is owned by their avatar (100 + net id).
                    int ownerWorldId = owner is { IsBot: false } ? ArenaNetIds.ToWorld(owner.SimId, LocalArenaSimId) : -1;
                    world.TriggerArenaMortarExplosion(
                        ev.X, ev.Y,
                        ArenaStreakSystem.MortarShellBlastRadius,
                        ArenaStreakSystem.MortarShellDamage,
                        ownerWorldId,
                        owner?.BotId,
                        (int)(owner?.Team ?? ArenaTeam.None));
                    if (IsLanHost)
                        _netHost!.Broadcast(new ArenaMortarImpactMessage(ev.X, ev.Y, ArenaStreakSystem.MortarShellBlastRadius));
                    break;
                }
                case ArenaMatchEventKind.RoundEnded:
                    _sfx?.Play("arena_match_end", 0.85f);
                    if (IsLanHost)
                        BroadcastArenaMatchSnapshot();
                    break;
                case ArenaMatchEventKind.RoundStarted:
                    _sfx?.Play("arena_start", 0.90f);
                    _arenaBotBrain.ResetForNewRound();
                    world.RefillArenaWeapons();
                    if (IsLanHost)
                        BroadcastArenaMatchSnapshot();
                    break;
                case ArenaMatchEventKind.MatchEnded:
                    _sfx?.Play("arena_match_end", 0.95f);
                    if (IsLanHost)
                        BroadcastArenaMatchSnapshot();
                    break;
            }
        }
        _arenaMatch.ClearEvents();
    }

    private void HandleCombatantRespawn(WorldScene world, string key, float x, float y)
    {
        if (_arenaMatch is null) return;
        var c = _arenaMatch.Find(key);
        if (c is null) return;

        if (!c.IsBot && c.SimId == LocalArenaSimId)
        {
            world.Player.Health.SetMaxAndRevive(c.MaxHealth);
            world.Player.BodyDamage.Reset();
            world.TeleportPlayerFeet(x, y);
            world.ArenaCombat.SetPlayerInvulnerable(2.0f);
            world.RefillArenaWeapons();
            world.EquipArenaWeapon(_arenaMatch.ActiveWeaponIdFor(c));
        }
        else if (c.IsBot)
        {
            var npc = _arenaBotNpcs.FirstOrDefault(n => string.Equals(n.Id, c.BotId, StringComparison.OrdinalIgnoreCase));
            if (npc is not null)
            {
                npc.Health.SetMaxAndRevive(c.MaxHealth);
                npc.BodyDamage.Reset();
                npc.X = x - Npc.BodyWidth * 0.5f;
                npc.Y = y - Npc.BodyHeight;
                npc.ArenaArmorHp = c.ArmorHp;
                npc.ArenaWeaponId = _arenaMatch.ActiveWeaponIdFor(c);
                npc.Path.Clear();
                npc.PathIndex = 0;
            }
        }
        else if (IsLanHost && !c.IsBot)
        {
            _netHost!.Broadcast(new ArenaRespawnNoticeMessage(c.SimId, x, y, c.MaxHealth, c.ArmorHp, c.GunGameTier));
        }
    }

    private void PlayStreakSfx(ArenaStreakKind kind)
    {
        switch (kind)
        {
            case ArenaStreakKind.UavRecon: _sfx?.Play("arena_uav", 0.85f); break;
            case ArenaStreakKind.HeavyFlakVest: _sfx?.Play("arena_flak", 0.85f); break;
            case ArenaStreakKind.MortarStrike: _sfx?.Play("arena_mortar_whistle", 0.95f); break;
        }
    }

    // ------------------------------------------------------------------ Match Lifecycle

    private void StartArenaMatchAsHost()
    {
        _arenaMatchSeed++;
        var cfg = _arenaLobby.Config.Sanitize(_arenaCatalog.Maps);
        _arenaLobby.Config = cfg;

        if (_arenaLobby.Find(LocalArenaSimId) is null)
            JoinLocalArenaLobby();
        else
            _arenaLobby.SetLoadout(LocalArenaSimId, _arenaLoadouts.Active, _arenaLoadouts.ActiveIndex);

        var tileMap = LookupMap(cfg.MapId);
        _arenaMatch = new ArenaMatchState(cfg, _arenaCatalog, _weapons, _lookCatalog, seed: _arenaMatchSeed)
        {
            LocalViewerSimId = LocalArenaSimId
        };
        _arenaMatch.InitializeFromLobby(_arenaLobby, tileMap);
        _arenaBotBrain.Reset();
        ResetArenaNetBookkeeping();

        // Broadcast ArenaMatchStartMessage to LAN guests
        if (IsLanHost)
        {
            var nets = _arenaMatch.Combatants.Select(c => new ArenaCombatantNet(
                c.Key, c.SimId, c.BotId ?? "", c.Name, (byte)c.Team,
                c.Loadout.PrimaryWeaponId, c.Loadout.SecondaryWeaponId, c.Loadout.PerkId,
                c.Loadout.OutfitId ?? "", c.Loadout.HeadgearId ?? "", c.X, c.Y)).ToList();
            _netHost!.Broadcast(new ArenaMatchStartMessage(
                (byte)cfg.Mode, cfg.MapId, cfg.ScoreLimit, cfg.TimeLimitSeconds, cfg.BotCount,
                (byte)cfg.BotDifficulty, (byte)cfg.Lighting, (byte)cfg.WeaponRule, PackConfigFlags(cfg),
                _arenaMatchSeed, nets, cfg.ManhuntHunterKey));
        }

        RequestArenaRecording();
        EnterArenaBattleground();
    }

    private void EnterArenaBattleground()
    {
        if (_arenaMatch is null) return;

        // Snapshot player look and apply loadout military outfit/headgear override if configured
        _arenaSavedLook ??= _wardrobe.Look;
        var overrideLook = LoadoutCatalog.ApplyLookOverride(_arenaSavedLook, _arenaLoadouts.Active, _lookCatalog);
        if (overrideLook != _wardrobe.Look)
        {
            _wardrobe.SetLook(overrideLook);
            BroadcastLocalLook();   // SetLook raises no LookChanged: tell the other players about the uniform
        }

        var local = _arenaMatch.FindPlayer(LocalArenaSimId);
        int spawnTileX = local is not null ? Math.Max(2, (int)(local.X / 16f)) : 6;
        int spawnTileY = local is not null ? Math.Max(2, (int)(local.Y / 16f)) : 6;

        SyncLightingFromClock();
        _events.Publish(new MapChangeRequest(_arenaMatch.Config.MapId, spawnTileX, spawnTileY));
    }

    private void AttachArenaMatchToScene(WorldScene world)
    {
        if (_arenaMatch is null) return;

        world.ArenaMatch = _arenaMatch;
        world.SyncArenaPlayerSprite();
        _arenaBotNpcs.Clear();

        // Spawn composed military bot NPCs (or Piggy override in Manhunt) for this battleground
        foreach (var c in _arenaMatch.Combatants)
        {
            if (!c.IsBot) continue;
            string spriteId;
            if (!string.IsNullOrEmpty(c.SpriteOverride))
            {
                spriteId = c.SpriteOverride!;
            }
            else
            {
                spriteId = c.BotId!;
                var botLook = c.Look ?? LoadoutCatalog.ApplyLookOverride(_lookCatalog.Default, c.Loadout, _lookCatalog);
                if (!_lookComposer.Apply(spriteId, botLook))
                {
                    _log.Error($"Arena bot sprite compose failed for {spriteId}, falling back to player sprite");
                    spriteId = "player";
                }
            }

            int tx = Math.Clamp((int)(c.X / world.Map.TileSize), 1, world.Map.Width - 2);
            int ty = Math.Clamp((int)(c.Y / world.Map.TileSize), 1, world.Map.Height - 2);
            var npc = new Npc(
                c.BotId!, c.Name, c.Name, world.Map.Id, tx, ty, world.Map.TileSize,
                dialogueId: "", colorKey: c.Team == ArenaTeam.Bravo ? "coral" : "sky",
                panic: PanicKind.Fight, isBackground: false, maxHealth: c.MaxHealth, spriteId: spriteId)
            {
                IsDynamic = true,
                ArenaTeam = (int)c.Team,
                ArenaWeaponId = _arenaMatch.ActiveWeaponIdFor(c),
                ArenaArmorHp = c.ArmorHp,
                Alerted = true,
                X = c.X - Npc.BodyWidth * 0.5f,
                Y = c.Y - Npc.BodyHeight
            };
            _arenaBotNpcs.Add(npc);
        }
        world.SetArenaNpcs(_arenaBotNpcs);

        // Configure Arena combat rules
        var match = _arenaMatch;
        var local = match.FindPlayer(LocalArenaSimId);
        int localArenaId = LocalArenaSimId;
        world.ArenaCombat.ArenaRules = new ArenaCombatRules
        {
            LocalTeam = (int)(local?.Team ?? ArenaTeam.None),
            FriendlyFire = match.Config.FriendlyFire,
            HeadshotsOnly = match.Config.HeadshotsOnly,
            DamageScale = match.Config.DamageScale,
            // Bodies and bullets carry world ids (100 + net id); combatants carry net ids.
            RemotePlayerTeam = worldSimId =>
                (int)(match.FindPlayer(ArenaNetIds.FromWorld(worldSimId, localArenaId))?.Team ?? ArenaTeam.None),
            IsBotInvulnerable = botId => match.FindBot(botId)?.SpawnProtection > 0f,
            LocalPlayerArmorAbsorb = dmg => local is null ? dmg : local.AbsorbArmorDamage(dmg),
            // One machine deals each hit: the shooter's machine reports PvP hits, the host owns guests' health.
            DeferRemoteHitsOnLocalPlayer = LanActive,
            DeferAllHitsOnLocalPlayer = IsLanGuest
        };

        if (local is not null)
        {
            world.Player.Health.SetMaxAndRevive(local.MaxHealth);
            world.Player.BodyDamage.Reset();
            world.TeleportPlayerFeet(local.X, local.Y);
            world.ArenaCombat.SetPlayerInvulnerable(2.0f);
            world.EquipArenaWeapon(_arenaMatch.ActiveWeaponIdFor(local));
        }

        world.OnArenaCombatEvent = OnArenaCombatEvent;
        world.OnArenaStreakRequested = OnLocalStreakRequested;
        world.OnArenaLoadoutRequested = () =>
        {
            if (!_loadoutScreen.IsOpen && _arenaMatch is not { Config.IsManhunt: true })
            {
                _reopenLobbyAfterLoadout = false;
                _loadoutScreen.Open(_arenaLoadouts, _arenaSavedLook ?? _wardrobe.Look);
            }
        };

        AttachRoyaleToScene(world);
        SyncLightingFromClock();
        _log.Info($"Arena match started: {_arenaMatch.Config.Mode} on {_arenaMatch.Config.MapId} ({_arenaMatch.Combatants.Count} fighters)");
    }

    private void OnLocalStreakRequested(float aimX, float aimY)
    {
        if (_arenaMatch is null) return;
        var local = _arenaMatch.FindPlayer(LocalArenaSimId);
        if (local is null) return;

        var ready = ArenaStreakSystem.HighestReady(local);
        if (ready == ArenaStreakKind.None) return;

        if (IsLanGuest)
        {
            _netClient!.Send(new ArenaStreakCallMessage(LocalNetId, (byte)ready, aimX, aimY));
            return;
        }

        // The StreakActivated event tells the guests (ProcessArenaMatchEvents).
        _arenaMatch.TryActivateStreak(local.Key, aimX, aimY);
    }

    private void OnArenaCombatEvent(CombatEvent e)
    {
        if (_arenaMatch is null) return;
        int localArenaId = LocalArenaSimId;

        // Gunfire: radar pings, and the host shows its bots' shots to the guests. (On a shot, e.Npc is the shooter.)
        if (e.Kind is CombatEventKind.Shot or CombatEventKind.MeleeSlash)
        {
            string shooterKey = e.Npc is { IsArenaBot: true } shooter
                ? ArenaCombatant.BotKey(shooter.Id)
                : ArenaNetIds.KeyFromWorld(e.OwnerPlayerId, localArenaId);
            if (e.Kind == CombatEventKind.Shot && shooterKey.Length > 0)
            {
                _arenaMatch.RecordShotForRadar(shooterKey, e.X, e.Y, e.WeaponId);
                RecordArenaShot(shooterKey, e.X, e.Y, e.WeaponId);
            }
            if (IsLanHost && e.Npc is { IsArenaBot: true } bot && !e.Remote)
                _netHost!.Broadcast(new NpcShotMessage(bot.Id, e.X + e.DirX * 96f, e.Y + e.DirY * 96f, e.WeaponId));
            return;
        }

        string attackerKey = e.OwnerNpcId is not null
            ? ArenaCombatant.BotKey(e.OwnerNpcId)
            : ArenaNetIds.KeyFromWorld(e.OwnerPlayerId, localArenaId);
        bool explosive = _weapons.TryGetValue(e.WeaponId, out var weapon) && weapon.IsExplosive;

        if (IsLanGuest)
        {
            // The host arbitrates damage, kills and scores. A guest only reports what its own gun did:
            // hits on other players, and its own blast catching itself.
            if (e.Kind == CombatEventKind.RemotePlayerHit && e.FromPlayer && e.Damage > 0)
                _netClient!.Send(PvpHitReport(ArenaNetIds.FromWorld(e.TileId, localArenaId), e, explosive));
            else if (e.Kind is CombatEventKind.PlayerHit or CombatEventKind.PlayerKilled &&
                     e.Deferred && e.Damage > 0 && e.OwnerNpcId is null && e.OwnerPlayerId == ArenaNetIds.LocalWorldId)
                _netClient!.Send(PvpHitReport(LocalNetId, e, explosive));
            return;
        }

        switch (e.Kind)
        {
            case CombatEventKind.NpcHit when e.Npc is { IsArenaBot: true } && e.Damage > 0:
                _arenaMatch.RecordDamage(attackerKey, ArenaCombatant.BotKey(e.Npc.Id), e.Damage);
                break;

            case CombatEventKind.NpcKilled when e.Npc is { IsArenaBot: true }:
                _arenaMatch.RecordKill(
                    attackerKey,
                    ArenaCombatant.BotKey(e.Npc.Id),
                    e.WeaponId,
                    headshot: e.HitZone == HitZone.Head,
                    directImpact: e.Critical && _weapons.TryGetValue(e.WeaponId, out var w1) && w1.IsExplosive);
                break;

            // A deferred hit (a guest's replayed bullet) is applied when that guest's report arrives.
            // A confirmed hit (Remote) was scored where it was confirmed, in ApplyHostArenaPvpDamage.
            case CombatEventKind.PlayerHit when e.Damage > 0 && !e.Deferred && !e.Remote:
                _arenaMatch.RecordDamage(attackerKey, ArenaCombatant.PlayerKey(LocalArenaSimId), e.Damage);
                break;

            case CombatEventKind.PlayerKilled when !e.Deferred && !e.Remote:
                _arenaMatch.RecordKill(
                    attackerKey,
                    ArenaCombatant.PlayerKey(LocalArenaSimId),
                    e.WeaponId,
                    headshot: e.HitZone == HitZone.Head,
                    directImpact: e.Critical && _weapons.TryGetValue(e.WeaponId, out var w2) && w2.IsExplosive);
                break;

            // The host's own bullets, blasts and bots on a guest's avatar. A replayed guest bullet (Remote) was
            // already reported by the guest who fired it.
            case CombatEventKind.RemotePlayerHit when e.Damage > 0 && !e.Remote:
                ApplyHostArenaPvpDamage(attackerKey, PvpHitReport(ArenaNetIds.FromWorld(e.TileId, localArenaId), e, explosive));
                break;
        }
    }

    /// <summary>A hit on a player as the host needs it: the damage, and where and how it landed for the wound.</summary>
    private ArenaPvpHitMessage PvpHitReport(int targetArenaId, in CombatEvent e, bool explosive) =>
        new(LocalNetId, targetArenaId, e.Damage, e.WeaponId, e.HitZone == HitZone.Head, explosive && e.Critical,
            (byte)e.Wound, (byte)e.HitZone, e.SpriteHitX, e.SpriteHitY, e.DirX, e.DirY, e.Traveled,
            e.Wound == WoundKind.Blast ? e.Radius : 0f);

    /// <summary>Host: a player (arena id = net id) took a confirmed hit from another player, a bot or a blast.</summary>
    private void ApplyHostArenaPvpDamage(string attackerKey, ArenaPvpHitMessage hit)
    {
        int targetArenaId = hit.TargetNetId, damage = hit.Damage;
        string weaponId = hit.WeaponId;
        bool headshot = hit.Headshot, directImpact = hit.DirectImpact;
        if (_arenaMatch is null || damage <= 0) return;
        var target = _arenaMatch.FindPlayer(targetArenaId);
        if (target is null || !target.Alive || target.Departed || target.SpawnProtection > 0f)
            return;
        if (_arenaMatch.Find(attackerKey) is { } attacker && !_arenaMatch.CanDamage(attacker, target))
            return;

        int dmg = headshot ? damage : target.AbsorbArmorDamage(damage);
        _arenaMatch.RecordDamage(attackerKey, target.Key, dmg);

        // The host's own body is the truth for its health: hurt it (with the wound and limbs that hit leaves),
        // and ArenaVitalsSync carries the loss over.
        if (target.SimId == LocalArenaSimId && _scenes.Current is WorldScene world)
        {
            if (dmg > 0 && !world.Player.Health.IsDead)
                world.ApplyConfirmedArenaHit(ConfirmedHit(hit, dmg, healthAfter: -1, ownsHealth: true));
            if (world.Player.Health.IsDead)
                _arenaMatch.RecordKill(attackerKey, target.Key, weaponId, headshot, directImpact);
            return;
        }

        target.Health = Math.Max(0, target.Health - dmg);
        // The guest's own machine puts the wound on its body; it hears before the next snapshot (same stream).
        if (dmg > 0)
            _netHost?.Send(target.SimId, new ArenaPvpWoundMessage(
                target.SimId, dmg, target.Health, hit.Wound, hit.Zone, hit.SpriteX, hit.SpriteY, hit.DirX, hit.DirY,
                weaponId, hit.Traveled, hit.BlastT, directImpact));
        if (target.Health <= 0)
            _arenaMatch.RecordKill(attackerKey, target.Key, weaponId, headshot, directImpact);
    }

    private static ConfirmedPlayerHit ConfirmedHit(ArenaPvpHitMessage hit, int damage, int healthAfter, bool ownsHealth) =>
        new(damage, healthAfter,
            Enum.IsDefined(typeof(WoundKind), hit.Wound) ? (WoundKind)hit.Wound : WoundKind.Bullet,
            hit.Headshot ? HitZone.Head : Enum.IsDefined(typeof(HitZone), hit.Zone) ? (HitZone)hit.Zone : HitZone.Torso,
            hit.SpriteX, hit.SpriteY, hit.DirX, hit.DirY, hit.WeaponId, hit.Traveled, hit.BlastT, hit.DirectImpact, ownsHealth);

    /// <summary>Host: a guest's bullet struck one of the Arena bots (guests can't deal NPC damage themselves).</summary>
    private void ApplyGuestArenaBotHit(NpcHitMessage hit, WorldScene? world)
    {
        if (_arenaMatch is null || world is null)
            return;
        var npc = _arenaBotNpcs.FirstOrDefault(n => string.Equals(n.Id, hit.NpcId, StringComparison.OrdinalIgnoreCase));
        if (npc is null || npc.IsDead || _arenaMatch.FindBot(npc.Id) is not { Alive: true } bot || bot.SpawnProtection > 0f)
            return;
        if (_arenaMatch.FindPlayer(hit.NetId) is { } shooter && !_arenaMatch.CanDamage(shooter, bot))
            return;

        int dmg = Math.Min(hit.Damage, 300);   // a sanity cap above a critical sniper headshot
        if (!hit.Headshot && npc.ArenaArmorHp > 0)
        {
            int absorbed = Math.Min(npc.ArenaArmorHp, dmg);
            npc.ArenaArmorHp -= absorbed;
            dmg -= absorbed;
        }

        // Raises NpcHit / NpcKilled with the guest as owner: OnArenaCombatEvent scores it like a local hit.
        world.ApplyRemoteNpcHit(npc, hit with { Damage = dmg });
    }

    /// <summary>
    /// The session is ending (quit to title, load, new game): drop any match and lobby seat without travelling,
    /// so the next world entered is plain town again.
    /// </summary>
    private void AbandonArena()
    {
        StopArenaRecording("abandoned");
        if (_scenes.Current is WorldScene royaleWorld)
            DetachRoyaleFromScene(royaleWorld);
        else
            ResetRoyaleSession();
        _arenaMatch = null;
        _arenaBotNpcs.Clear();
        _arenaBotBrain.Reset();
        _arenaLobby.ClearMembers();
        _inArenaLobbyMap = false;
        _reopenLobbyAfterLoadout = false;
        ResetArenaNetBookkeeping();
        if (_arenaSavedLook is not null)
        {
            _wardrobe.SetLook(_arenaSavedLook);
            _arenaSavedLook = null;
            BroadcastLocalLook();
        }

        if (_loadoutScreen is { IsOpen: true }) _loadoutScreen.Close();
        if (_arenaLobbyScreen is { IsOpen: true }) _arenaLobbyScreen.Close();
        if (_scenes.Current is WorldScene activeWorld)
        {
            activeWorld.ArenaMatch = null;
            activeWorld.SyncArenaPlayerSprite();
        }
    }

    /// <summary>A save made mid-match (or an old save on a battleground) resumes in the lobby, out of uniform.</summary>
    private bool IsArenaBattleground(string mapId) => _arenaCatalog is not null && _arenaCatalog.IsBattlegroundMap(mapId);

    // ------------------------------------------------------------------ IFrontEndHost (Arena)
    public bool InArenaMatch => _arenaMatch is not null && _scenes.Current is WorldScene;

    public bool LeavingArenaEndsItForAll => IsLanHost;

    public void LeaveArenaMatch()
    {
        if (!InArenaMatch)
            return;
        _frontEnd.Close();
        _log.Info("Arena: left the match early");
        ReturnFromArenaMatch();
    }

    private void ReturnFromArenaMatch()
    {
        bool wasHost = IsLanHost;
        StopArenaRecording("left");
        if (_scenes.Current is WorldScene royaleWorld)
            DetachRoyaleFromScene(royaleWorld);
        else
            ResetRoyaleSession();
        _arenaMatch = null;
        _arenaBotNpcs.Clear();
        _arenaBotBrain.Reset();
        _arenaLobby.ResetReady();
        ResetArenaNetBookkeeping();

        if (_arenaSavedLook is not null)
        {
            _wardrobe.SetLook(_arenaSavedLook);
            _arenaSavedLook = null;
            BroadcastLocalLook();   // back in town clothes for everyone
        }

        if (_scenes.Current is WorldScene world)
        {
            world.ArenaMatch = null;
            world.SyncArenaPlayerSprite();
            world.ClearArenaNpcs();
            world.ArenaCombat.ArenaRules = null;
            world.Player.Health.SetMaxAndRevive(Player.DefaultMaxHealth);
            world.Player.BodyDamage.Reset();
        }

        if (wasHost)
        {
            _netHost!.Broadcast(new ArenaMatchReturnMessage());
            BroadcastArenaLobbySnapshot();
        }

        SyncLightingFromClock();
        _events.Publish(new MapChangeRequest(ArenaLobbyMapId, ArenaLobbyX, ArenaLobbyY));
    }

    // ------------------------------------------------------------------ Drawing

    private void DrawArenaPixels()
    {
        if (_arenaMatch is not null && _scenes.Current is WorldScene world && !_cutscene.Active && !_frontEnd.IsOpen)
        {
            if (_arenaMatch.Config.IsBattleRoyale)
                DrawRoyalePixels(world);
            else
                _arenaRadarView.DrawPixels(_spriteBatch, _arenaMatch, world.Map, LocalArenaSimId);
            if (!((_royaleMapOpen || _royaleBag is { IsOpen: true }) && IsRoyaleRunning))
                _arenaMedalView.DrawPixels(_spriteBatch, _arenaMatch, LocalArenaSimId);
            _arenaHudView.DrawPixels(_spriteBatch, _arenaMatch, LocalArenaSimId, world.ArenaCombat.Gun, world.ArenaScoreboardHeld);
        }

        if (_arenaLobbyScreen is { IsOpen: true })
            _arenaLobbyScreen.DrawPixels(_spriteBatch, _arenaLobby, LocalArenaSimId, canEditConfig: !IsLanGuest);
        if (_loadoutScreen is { IsOpen: true })
            _loadoutScreen.DrawPixels(_spriteBatch);
    }

    private void DrawArenaText(in UiText text)
    {
        if (_arenaMatch is not null && _scenes.Current is WorldScene world && !_cutscene.Active && !_frontEnd.IsOpen)
        {
            if (_arenaMatch.Config.IsBattleRoyale)
                DrawRoyaleText(text, world);
            else
                _arenaRadarView.DrawText(text, _arenaMatch, LocalArenaSimId);
            if (!((_royaleMapOpen || _royaleBag is { IsOpen: true }) && IsRoyaleRunning))
                _arenaMedalView.DrawText(text, _arenaMatch, LocalArenaSimId);
            _arenaHudView.DrawText(text, _arenaMatch, LocalArenaSimId, world.ArenaCombat.Gun, world.ArenaScoreboardHeld);
        }

        if (_arenaLobbyScreen is { IsOpen: true })
            _arenaLobbyScreen.DrawText(text, _arenaLobby, LocalArenaSimId, canEditConfig: !IsLanGuest);
        if (_loadoutScreen is { IsOpen: true })
            _loadoutScreen.DrawText(text);
    }

    // ------------------------------------------------------------------ LAN Sync Helpers

    private static byte PackConfigFlags(ArenaMatchConfig c)
    {
        byte f = 0;
        if (c.Hardcore) f |= 1;
        if (c.HeadshotsOnly) f |= 2;
        if (c.KillstreaksEnabled) f |= 4;
        if (c.FriendlyFire) f |= 8;
        if (c.RoyaleRichLoot) f |= 16;
        f |= (byte)((Math.Clamp(c.RoyaleStormPace, 0, 2) & 3) << 5);
        return f;
    }

    private static ArenaMatchConfig UnpackConfig(
        byte mode, string mapId, int score, int time, int bots, byte diff, byte light, byte rule, byte flags,
        string manhuntHunterKey = "") =>
        new(
            Mode: (ArenaModeKind)Math.Clamp((int)mode, 0, ArenaMatchConfig.ModeCount - 1),
            MapId: mapId,
            ScoreLimit: score,
            TimeLimitSeconds: time,
            BotCount: bots,
            BotDifficulty: (BotDifficulty)Math.Clamp((int)diff, 0, 4),
            Lighting: (ArenaLightingPreset)Math.Clamp((int)light, 0, 3),
            WeaponRule: (ArenaWeaponRule)Math.Clamp((int)rule, 0, 5),
            Hardcore: (flags & 1) != 0,
            HeadshotsOnly: (flags & 2) != 0,
            KillstreaksEnabled: (flags & 4) != 0,
            FriendlyFire: (flags & 8) != 0,
            RoyaleRichLoot: (flags & 16) != 0,
            RoyaleStormPace: Math.Min(2, (flags >> 5) & 3),
            ManhuntHunterKey: manhuntHunterKey ?? "");

    private void SendArenaLobbyAction(ArenaLobbyActionKind kind, byte value)
    {
        if (_netClient is null || !_lanJoined) return;
        var l = _arenaLoadouts.Active;
        _netClient.Send(new ArenaLobbyActionMessage(
            LocalNetId, kind, value, LocalArenaName, l.Name,
            l.PrimaryWeaponId, l.SecondaryWeaponId, l.PerkId,
            l.OutfitId ?? "", l.HeadgearId ?? ""));
    }

    private void BroadcastArenaLobbySnapshot()
    {
        if (!IsLanHost) return;
        var cfg = _arenaLobby.Config;
        var members = _arenaLobby.Members.Select(m => new ArenaLobbyMemberNet(
            m.SimId, m.Name, (byte)m.Team, m.Ready, m.Loadout.Name,
            m.Loadout.PrimaryWeaponId, m.Loadout.SecondaryWeaponId, m.Loadout.PerkId,
            m.Loadout.OutfitId ?? "", m.Loadout.HeadgearId ?? "")).ToList();
        _netHost!.Broadcast(new ArenaLobbySnapshotMessage(
            (byte)cfg.Mode, cfg.MapId, cfg.ScoreLimit, cfg.TimeLimitSeconds, cfg.BotCount,
            (byte)cfg.BotDifficulty, (byte)cfg.Lighting, (byte)cfg.WeaponRule, PackConfigFlags(cfg), members,
            cfg.ManhuntHunterKey));
    }

    private void BroadcastArenaMatchSnapshot()
    {
        if (!IsLanHost || _arenaMatch is null) return;
        var rows = _arenaMatch.Combatants.Select(c => new ArenaScoreRowNet(
            c.Key, c.Kills, c.Deaths, c.Assists, c.Headshots, c.BestStreak,
            c.GunGameTier, c.Alive, c.Health, c.ArmorHp, c.CurrentStreak, c.StreakFlags)).ToList();
        _netHost!.Broadcast(new ArenaMatchSnapshotMessage(
            (byte)_arenaMatch.Phase, _arenaMatch.PhaseTimer, _arenaMatch.TimeRemaining,
            _arenaMatch.AlphaScore, _arenaMatch.BravoScore, _arenaMatch.WinnerHeadline, rows,
            _arenaMatch.RoundNumber, _arenaMatch.RoundHeadline));
    }

    private bool HandleHostArenaNetMessage(int netId, NetMessage message)
    {
        if (HandleHostRoyaleMessage(netId, message))
            return true;
        switch (message)
        {
            case ArenaLobbyActionMessage act:
            {
                var loadout = LoadoutCatalog.Sanitize(
                    new LoadoutDef($"lan_{netId}", act.LoadoutName, act.PrimaryId, act.SecondaryId, act.PerkId,
                        string.IsNullOrEmpty(act.OutfitId) ? null : act.OutfitId,
                        string.IsNullOrEmpty(act.HeadgearId) ? null : act.HeadgearId),
                    0, _weapons, _lookCatalog);
                switch (act.Kind)
                {
                    case ArenaLobbyActionKind.Join:
                        _arenaLobby.JoinOrUpdate(netId, string.IsNullOrWhiteSpace(act.Name) ? NetProtocol.PlayerLabel(netId) : act.Name, loadout);
                        break;
                    case ArenaLobbyActionKind.Leave:
                        _arenaLobby.Leave(netId);
                        break;
                    case ArenaLobbyActionKind.ToggleTeam:
                        if (_arenaLobby.Find(netId) is { } tm)
                            _arenaLobby.SetTeam(netId, tm.Team == ArenaTeam.Alpha ? ArenaTeam.Bravo : ArenaTeam.Alpha);
                        break;
                    case ArenaLobbyActionKind.ToggleReady:
                        if (_arenaLobby.Find(netId) is { } rm)
                            _arenaLobby.SetReady(netId, !rm.Ready);
                        break;
                    case ArenaLobbyActionKind.UpdateLoadout:
                        _arenaLobby.SetLoadout(netId, loadout, act.Value);
                        break;
                }
                BroadcastArenaLobbySnapshot();
                return true;
            }
            case ArenaPvpHitMessage hit:
                ApplyHostArenaPvpDamage(ArenaCombatant.PlayerKey(netId), hit with { Damage = Math.Min(hit.Damage, 250) });
                return true;
            case ArenaStreakCallMessage streak:
                // The StreakActivated event broadcasts it (ProcessArenaMatchEvents).
                _arenaMatch?.TryActivateStreak(ArenaCombatant.PlayerKey(netId), streak.TargetX, streak.TargetY);
                return true;
        }
        return false;
    }

    private bool HandleGuestArenaNetMessage(NetMessage message)
    {
        if (HandleGuestRoyaleMessage(message))
            return true;
        switch (message)
        {
            case ArenaLobbySnapshotMessage snap:
                _arenaLobby.Config = UnpackConfig(snap.Mode, snap.MapId, snap.ScoreLimit, snap.TimeLimitSeconds,
                    snap.BotCount, snap.BotDifficulty, snap.Lighting, snap.WeaponRule, snap.Flags, snap.ManhuntHunterKey);
                foreach (var old in _arenaLobby.Members.Select(m => m.SimId).ToList())
                    _arenaLobby.Leave(old);
                foreach (var m in snap.Members)
                {
                    var ld = new LoadoutDef($"lan_{m.NetId}", m.LoadoutName, m.PrimaryId, m.SecondaryId, m.PerkId,
                        string.IsNullOrEmpty(m.OutfitId) ? null : m.OutfitId,
                        string.IsNullOrEmpty(m.HeadgearId) ? null : m.HeadgearId);
                    var added = _arenaLobby.JoinOrUpdate(m.NetId, m.Name, ld);
                    added.Team = (ArenaTeam)m.Team;
                    added.Ready = m.Ready;
                }
                return true;

            case ArenaMatchStartMessage start:
            {
                // Only the players seated at the desk fight. Anyone else (in town, or who walked in later) stays
                // where they are instead of being dropped onto the battleground with no fighter of their own.
                if (!start.Combatants.Any(x => string.IsNullOrEmpty(x.BotId) && x.NetId == LocalNetId))
                    return true;
                _arenaLobbyScreen.Close();
                _loadoutScreen.Close();
                ResetArenaNetBookkeeping();
                var cfg = UnpackConfig(start.Mode, start.MapId, start.ScoreLimit, start.TimeLimitSeconds,
                    start.BotCount, start.BotDifficulty, start.Lighting, start.WeaponRule, start.Flags, start.ManhuntHunterKey);
                _arenaMatch = new ArenaMatchState(cfg, _arenaCatalog, _weapons, _lookCatalog, start.Seed)
                {
                    LocalViewerSimId = LocalNetId
                };
                RequestArenaRecording();
                int huntedCount = Math.Max(1, start.Combatants.Count(x => (ArenaTeam)x.Team != ArenaTeam.Bravo));
                int hunterMaxHp = ArenaMatchState.ManhuntHunterMaxHealth(huntedCount);
                foreach (var c in start.Combatants)
                {
                    var ld = new LoadoutDef(c.Key, c.Name, c.PrimaryId, c.SecondaryId, c.PerkId,
                        string.IsNullOrEmpty(c.OutfitId) ? null : c.OutfitId,
                        string.IsNullOrEmpty(c.HeadgearId) ? null : c.HeadgearId);
                    var team = (ArenaTeam)c.Team;
                    var combatant = new ArenaCombatant(c.Key, c.NetId, string.IsNullOrEmpty(c.BotId) ? null : c.BotId, c.Name, team, ld)
                    {
                        X = c.SpawnX,
                        Y = c.SpawnY
                    };
                    if (cfg.IsManhunt)
                        combatant.PrepareForSpawn(team == ArenaTeam.Bravo ? hunterMaxHp : cfg.BaseMaxHealth, armorOverride: 0);
                    else
                        combatant.PrepareForSpawn(cfg.BaseMaxHealth);
                    _arenaMatch.AddCombatant(combatant);
                    if (cfg.IsManhunt && team == ArenaTeam.Bravo)
                        _arenaMatch.RegisterManhuntHunter(combatant.Key);
                }
                EnterArenaBattleground();
                return true;
            }

            case ArenaMatchSnapshotMessage snap when _arenaMatch is not null:
            {
                var prevPhase = _arenaMatch.Phase;
                _arenaMatch.AlphaScore = snap.AlphaScore;
                _arenaMatch.BravoScore = snap.BravoScore;
                var snapPhase = (ArenaMatchPhase)snap.Phase;
                if (snapPhase != ArenaMatchPhase.PostMatch)
                    _arenaMatch.ApplyGuestRoundState(snapPhase, snap.PhaseTimer, snap.TimeRemaining, snap.RoundNumber, snap.RoundHeadline);
                foreach (var row in snap.Rows)
                {
                    if (_arenaMatch.Find(row.Key) is not { } c)
                        continue;
                    byte oldFlags = c.StreakFlags;
                    c.Kills = row.Kills;
                    c.Deaths = row.Deaths;
                    c.Assists = row.Assists;
                    c.Headshots = row.Headshots;
                    c.BestStreak = row.BestStreak;
                    c.CurrentStreak = row.CurrentStreak;
                    c.StreakFlags = row.StreakFlags;
                    c.GunGameTier = row.GunGameTier;
                    c.Alive = row.Alive;
                    c.Health = row.Health;
                    c.ArmorHp = row.ArmorHp;
                    if (!c.IsBot && c.SimId == LocalArenaSimId)
                    {
                        AnnounceGuestStreaks(oldFlags, row.StreakFlags);
                        MirrorGuestVitals(c);
                    }
                }
                if (snapPhase == ArenaMatchPhase.PostMatch && _arenaMatch.Phase != ArenaMatchPhase.PostMatch)
                    _arenaMatch.EndMatch();
                PlayGuestPhaseCues(prevPhase, _arenaMatch.Phase, snap.PhaseTimer);
                return true;
            }

            case ArenaKillNoticeMessage kill when _arenaMatch is not null:
                // Scores come in the host's snapshot; this is the kill feed, medals, killer cam and the fall.
                _arenaMatch.ApplyRemoteKill(kill.KillerKey, kill.VictimKey, kill.WeaponId, kill.Headshot, kill.DirectImpact,
                    kill.KillerHealth, kill.KillerArmor, kill.KillerMaxHealth, kill.Placement);
                OnRoyaleKill(kill.KillerKey, kill.VictimKey);
                if (_arenaMatch.FindPlayer(LocalArenaSimId) is { } victim &&
                    string.Equals(victim.Key, kill.VictimKey, StringComparison.OrdinalIgnoreCase))
                    MirrorGuestVitals(victim);
                return true;

            case ArenaPvpWoundMessage wound when _arenaMatch is not null && wound.TargetNetId == LocalNetId:
                if (_scenes.Current is WorldScene ww)
                {
                    var asHit = new ArenaPvpHitMessage(0, wound.TargetNetId, wound.Damage, wound.WeaponId,
                        wound.Zone == (byte)HitZone.Head, wound.Direct, wound.Wound, wound.Zone, wound.SpriteX, wound.SpriteY,
                        wound.DirX, wound.DirY, wound.Traveled, wound.BlastT);
                    ww.ApplyConfirmedArenaHit(ConfirmedHit(asHit, wound.Damage, Math.Max(0, wound.HealthAfter), ownsHealth: false));
                }
                if (_arenaMatch.FindPlayer(LocalNetId) is { } hurt)
                    hurt.Health = Math.Max(0, wound.HealthAfter);
                return true;

            case ArenaMortarImpactMessage impact when _arenaMatch is not null:
                if (_scenes.Current is WorldScene mw)
                    mw.ShowArenaExplosion(impact.X, impact.Y, impact.Radius);
                return true;

            case ArenaRespawnNoticeMessage resp when _arenaMatch is not null && resp.TargetNetId == LocalNetId:
                if (_scenes.Current is WorldScene w && _arenaMatch.FindPlayer(LocalNetId) is { } lc)
                {
                    lc.GunGameTier = resp.GunGameTier;
                    if (_arenaMatch.Config.IsBattleRoyale)
                        lc.PrepareForSpawn(resp.Health > 0 ? resp.Health : _arenaMatch.Config.BaseMaxHealth, resp.ArmorHp, RoyaleConsumables.MaxShield);
                    else
                        lc.PrepareForSpawn(resp.Health > 0 ? resp.Health : _arenaMatch.Config.BaseMaxHealth, armorOverride: resp.ArmorHp);
                    HandleCombatantRespawn(w, lc.Key, resp.X, resp.Y);
                }
                return true;

            case ArenaStreakCallMessage streak when _arenaMatch is not null:
            {
                var kind = (ArenaStreakKind)streak.StreakKind;
                if (!Enum.IsDefined(typeof(ArenaStreakKind), kind))
                    return true;
                string key = string.IsNullOrEmpty(streak.CombatantKey) ? ArenaCombatant.PlayerKey(streak.NetId) : streak.CombatantKey;
                _arenaMatch.ApplyRemoteStreak(key, kind, streak.TargetX, streak.TargetY);
                PlayStreakSfx(kind);
                return true;
            }

            case ArenaMatchReturnMessage:
                if (_arenaMatch is not null)
                    ReturnFromArenaMatch();
                return true;
        }
        return false;
    }

    /// <summary>Per-match LAN state: who reached the battleground, the guest's bot smoothing, cue counters.</summary>
    private void ResetArenaNetBookkeeping()
    {
        _arenaFieldSeen.Clear();
        _arenaMatchAge = 0f;
        _arenaBotSync.Clear();
        _guestCountdownShown = 0;
    }

    /// <summary>
    /// Guest: the host owns this player's health. Copy it onto the local body, and when the host says this
    /// player is dead, the body falls here too (it used to keep standing, unhittable, until the respawn).
    /// </summary>
    private void MirrorGuestVitals(ArenaCombatant local)
    {
        if (_scenes.Current is not WorldScene world || world.Player.Health.IsDead)
            return;
        if (local.Alive)
            world.Player.Health.Set(local.Health);
        else
            world.Player.Health.Damage(world.Player.Health.Current);
    }

    /// <summary>Guest: a killstreak the host just made ready gets the same medal and sound as on the host.</summary>
    private void AnnounceGuestStreaks(byte oldFlags, byte newFlags)
    {
        if (_arenaMatch is null)
            return;
        int fresh = newFlags & ~oldFlags;
        foreach (var kind in new[] { ArenaStreakKind.UavRecon, ArenaStreakKind.HeavyFlakVest, ArenaStreakKind.MortarStrike })
        {
            int bit = kind switch { ArenaStreakKind.UavRecon => 1, ArenaStreakKind.HeavyFlakVest => 2, _ => 4 };
            if ((fresh & bit) == 0)
                continue;
            var name = ArenaStreakSystem.StreakName(kind);
            _arenaMatch.Medals.Enqueue($"streak_{(int)kind}", $"{name.ToUpperInvariant()} READY", "Activate killstreak", "gold");
            _sfx?.Play("arena_medal", 0.90f);
        }
    }

    /// <summary>Guest: countdown, go, and end sounds, read off the host's phase (a guest's match doesn't step).</summary>
    private void PlayGuestPhaseCues(ArenaMatchPhase before, ArenaMatchPhase after, float phaseTimer)
    {
        if (after == ArenaMatchPhase.Warmup)
        {
            if (before != ArenaMatchPhase.Warmup)
                _guestCountdownShown = 0;
            int ceil = (int)MathF.Ceiling(MathF.Max(0f, phaseTimer));
            if (ceil >= 1 && ceil <= 3 && ceil != _guestCountdownShown)
            {
                _guestCountdownShown = ceil;
                _sfx?.Play("arena_countdown", 0.85f);
            }
        }
        else if (before == ArenaMatchPhase.Warmup && after == ArenaMatchPhase.Playing)
        {
            _sfx?.Play("arena_start", 0.95f);
        }
        else if (before != after && after is ArenaMatchPhase.RoundEnd or ArenaMatchPhase.PostMatch)
        {
            _sfx?.Play("arena_match_end", 0.9f);
            if (after == ArenaMatchPhase.PostMatch && _arenaMatch is not null)
                _events.Publish(new MarketGameEvent("arena_match", _arenaMatch.Config.MapId));
        }
    }

    // ------------------------------------------------------------------ Debug Console

    private string OnConsoleArena(string[] args)
    {
        if (args.Length == 0)
            return "arena goto | arena start <tdm|ffa|gungame|flashlight|manhunt|royale> [pitch|killhouse|yard|ribnita] [random|me|bot | royale bots] | arena bots <0-10> [diff]";

        var sub = args[0].ToLowerInvariant();
        if (sub == "goto")
        {
            _events.Publish(new MapChangeRequest(ArenaLobbyMapId, ArenaLobbyX, ArenaLobbyY));
            return "Teleported to Malaya Sportivnaya Arena Lobby.";
        }
        if (sub == "bots")
        {
            int count = args.Length >= 2 && int.TryParse(args[1], out var n) ? Math.Clamp(n, 0, 10) : 5;
            var diff = _arenaLobby.Config.BotDifficulty;
            if (args.Length >= 3 && Enum.TryParse<BotDifficulty>(args[2], true, out var d))
                diff = d;
            _arenaLobby.Config = _arenaLobby.Config with { BotCount = count, BotDifficulty = diff };
            BroadcastArenaLobbySnapshot();
            return $"Arena bots set to {count} ({diff}).";
        }
        if (sub == "start")
        {
            var mode = ArenaModeKind.TeamDeathmatch;
            if (args.Length >= 2)
            {
                mode = args[1].ToLowerInvariant() switch
                {
                    "ffa" => ArenaModeKind.FreeForAll,
                    "gg" or "gungame" => ArenaModeKind.GunGame,
                    "flashlight" or "flash" or "fl" => ArenaModeKind.Flashlight,
                    "manhunt" or "mh" or "piggy" => ArenaModeKind.Manhunt,
                    "royale" or "br" or "battleroyale" => ArenaModeKind.BattleRoyale,
                    _ => ArenaModeKind.TeamDeathmatch
                };
            }
            string mapId = _arenaLobby.Config.MapId;
            if (args.Length >= 3)
            {
                mapId = args[2].ToLowerInvariant() switch
                {
                    "killhouse" => "arena_killhouse",
                    "yard" => "arena_yard",
                    "pitch" => "arena_pitch",
                    "ribnita" or "outskirts" => "royale_ribnita",
                    _ => args[2]
                };
            }
            string hunterKey = _arenaLobby.Config.ManhuntHunterKey;
            if (mode == ArenaModeKind.Manhunt && args.Length >= 4)
            {
                hunterKey = args[3].ToLowerInvariant() switch
                {
                    "me" or "player" or "self" => ArenaCombatant.PlayerKey(LocalArenaSimId),
                    "bot" or "ai" => "bot",
                    "random" or "any" => "",
                    _ => args[3]
                };
            }
            int bots = Math.Max(1, _arenaLobby.Config.BotCount);
            if (mode == ArenaModeKind.BattleRoyale)
            {
                if (args.Length < 3 && !string.Equals(mapId, "royale_ribnita", StringComparison.OrdinalIgnoreCase))
                    mapId = "royale_ribnita";
                bots = args.Length >= 4 && int.TryParse(args[3], out int nb)
                    ? Math.Clamp(nb, 1, ArenaMatchConfig.MaxRoyaleBots)
                    : Math.Max(bots, ArenaMatchConfig.DefaultRoyaleBots);
                _arenaLobby.Config = _arenaLobby.Config with { Lighting = ArenaLightingPreset.Day };
            }
            int timeLimit = mode == ArenaModeKind.Manhunt ? 120 : _arenaLobby.Config.TimeLimitSeconds;
            _arenaLobby.Config = _arenaLobby.Config with
            {
                Mode = mode,
                MapId = mapId,
                BotCount = bots,
                TimeLimitSeconds = timeLimit,
                ManhuntHunterKey = hunterKey
            };
            StartArenaMatchAsHost();
            return $"Started Arena {mode} on {mapId} with {bots} bots.";
        }
        return "Unknown arena command. Try: arena goto | arena start manhunt killhouse me | arena bots 6 hardened";
    }

    // ------------------------------------------------------------------ Screenshot Harness Staging

    private void StageHarnessArenaLobby()
    {
        JoinLocalArenaLobby();
        _arenaLobby.Config = _arenaLobby.Config with
        {
            Mode = ArenaModeKind.Flashlight,
            MapId = "arena_killhouse",
            BotCount = 5
        };
        _arenaLobbyScreen.Open();
    }

    private void StageHarnessArenaFlashlight(WorldScene world, bool teams = false)
    {
        JoinLocalArenaLobby();
        var cfg = new ArenaMatchConfig(
            Mode: teams ? ArenaModeKind.TeamDeathmatch : ArenaModeKind.Flashlight,
            MapId: world.Map.Id,
            ScoreLimit: 20,
            BotCount: 3,
            BotDifficulty: BotDifficulty.Hardened,
            Lighting: ArenaLightingPreset.Flashlight);
        _arenaLobby.Config = cfg;
        _arenaMatch = new ArenaMatchState(cfg, _arenaCatalog, _weapons, _lookCatalog, seed: 42)
        {
            LocalViewerSimId = LocalArenaSimId
        };
        _arenaMatch.InitializeFromLobby(_arenaLobby, world.Map);
        for (int i = 0; i < 35; i++)
            _arenaMatch.Step(0.1f, world.Map);

        AttachArenaMatchToScene(world);

        float cx = _harness.CenterX;
        float cy = _harness.CenterY;
        world.TeleportPlayerFeet(cx, cy);
        world.CenterCamera(cx, cy);
        world.Combat.KeepGunDrawn = true;
        var aimIntent = new PlayerIntent(
            0, 0, 0, false,
            pointerActive: true,
            pointerX: Game1.VirtualWidth / 2f + 100f,
            pointerY: Game1.VirtualHeight / 2f - 8f,
            aimX: cx + 100f,
            aimY: cy - 8f);
        world.Combat.UpdatePointer(aimIntent);
        world.Player.Update(world.Map, aimIntent, 0.016f, Facing.East);

        // Place Bot 0 in front of player inside the cone (firing!), Bot 1 & Bot 2 in the dark (also firing!).
        if (_arenaBotNpcs.Count >= 1)
        {
            var b0 = _arenaBotNpcs[0];
            b0.X = cx + 92f - Npc.BodyWidth * 0.5f;
            b0.Y = cy - 4f - Npc.BodyHeight;
            b0.Facing = Facing.West;
            b0.AimTargetX = cx;
            b0.AimTargetY = cy;
            world.ArenaCombat.FireNpc(b0, cx, cy, world.Map, "rifle");
        }
        if (_arenaBotNpcs.Count >= 2)
        {
            var b1 = _arenaBotNpcs[1];
            b1.X = cx - 88f - Npc.BodyWidth * 0.5f;
            b1.Y = cy + 36f - Npc.BodyHeight;
            b1.Facing = Facing.East;
            b1.AimTargetX = cx - 20f;
            b1.AimTargetY = cy + 36f;
            world.ArenaCombat.FireNpc(b1, cx - 20f, cy + 36f, world.Map, "rifle");
        }
        if (_arenaBotNpcs.Count >= 3)
        {
            var b2 = _arenaBotNpcs[2];
            b2.X = cx - 40f - Npc.BodyWidth * 0.5f;
            b2.Y = cy - 64f - Npc.BodyHeight;
            b2.Facing = Facing.South;
            b2.AimTargetX = cx - 40f;
            b2.AimTargetY = cy;
            world.ArenaCombat.FireNpc(b2, cx - 40f, cy, world.Map, "shotgun");
        }

        // Step a tiny slice so live tracers and muzzle flashes are mid-flight on the captured frame.
        world.ArenaCombat.Step(0.025f, world.Map, world.VisibleNpcs, world.Player);
        world.Combat.FinishFrame(0.025f, world.Player);
        world.TickBodies(0.016f, _arenaBotNpcs);
    }

    private void StageHarnessArenaLobbyManhunt()
    {
        JoinLocalArenaLobby();
        _arenaLobby.Config = _arenaLobby.Config with
        {
            Mode = ArenaModeKind.Manhunt,
            MapId = "arena_killhouse",
            TimeLimitSeconds = 120,
            BotCount = 5,
            ManhuntHunterKey = ArenaCombatant.PlayerKey(LocalArenaSimId)
        };
        _arenaLobbyScreen.Open();
    }

    private void StageHarnessArenaManhunt(WorldScene world, bool viewerIsPiggy)
    {
        JoinLocalArenaLobby();
        string hunterKey = viewerIsPiggy ? ArenaCombatant.PlayerKey(LocalArenaSimId) : "bot";
        var cfg = new ArenaMatchConfig(
            Mode: ArenaModeKind.Manhunt,
            MapId: world.Map.Id,
            ScoreLimit: ArenaMatchConfig.ManhuntRoundsToWin,
            TimeLimitSeconds: 120,
            BotCount: 4,
            BotDifficulty: BotDifficulty.Hardened,
            Lighting: ArenaLightingPreset.Flashlight,
            ManhuntHunterKey: hunterKey);
        _arenaLobby.Config = cfg;
        _arenaMatch = new ArenaMatchState(cfg, _arenaCatalog, _weapons, _lookCatalog, seed: 77)
        {
            LocalViewerSimId = LocalArenaSimId
        };
        _arenaMatch.InitializeFromLobby(_arenaLobby, world.Map);
        for (int i = 0; i < 35; i++)
            _arenaMatch.Step(0.1f, world.Map);

        AttachArenaMatchToScene(world);

        float cx = _harness.CenterX;
        float cy = _harness.CenterY;
        world.TeleportPlayerFeet(cx, cy);
        world.CenterCamera(cx, cy);
        world.Combat.KeepGunDrawn = true;

        var aimIntent = new PlayerIntent(
            0, 0, 0, false,
            pointerActive: true,
            pointerX: Game1.VirtualWidth / 2f + 90f,
            pointerY: Game1.VirtualHeight / 2f - 4f,
            aimX: cx + 90f,
            aimY: cy - 4f);
        world.Combat.UpdatePointer(aimIntent);
        world.Player.Update(world.Map, aimIntent, 0.016f, Facing.East);

        if (!viewerIsPiggy)
        {
            // Hunted view: shine flashlight directly onto bloody Piggy charging with knife,
            // while another Hunted bot fires in the dark outside the cone (staying invisible!).
            var piggyNpc = _arenaBotNpcs.FirstOrDefault(n => _arenaMatch.IsHunter(_arenaMatch.FindBot(n.Id)));
            var others = _arenaBotNpcs.Where(n => !ReferenceEquals(n, piggyNpc)).ToList();

            if (piggyNpc is not null)
            {
                piggyNpc.X = cx + 62f - Npc.BodyWidth * 0.5f;
                piggyNpc.Y = cy - 2f - Npc.BodyHeight;
                piggyNpc.Facing = Facing.West;
                piggyNpc.AimTargetX = cx;
                piggyNpc.AimTargetY = cy;
                if (_arenaMatch.FindBot(piggyNpc.Id) is { } pc) { pc.X = cx + 62f; pc.Y = cy - 2f; }
            }
            if (others.Count >= 1)
            {
                var h0 = others[0];
                h0.X = cx - 78f - Npc.BodyWidth * 0.5f;
                h0.Y = cy + 32f - Npc.BodyHeight;
                h0.Facing = Facing.East;
                h0.AimTargetX = cx - 12f;
                h0.AimTargetY = cy + 32f;
                if (_arenaMatch.FindBot(h0.Id) is { } hc) { hc.X = cx - 78f; hc.Y = cy + 32f; hc.AimAngle = 0f; }
                world.ArenaCombat.FireNpc(h0, cx - 12f, cy + 32f, world.Map, "pistol");
            }
            if (others.Count >= 2)
            {
                var h1 = others[1];
                h1.X = cx - 32f - Npc.BodyWidth * 0.5f;
                h1.Y = cy - 68f - Npc.BodyHeight;
                h1.Facing = Facing.South;
                h1.AimTargetX = cx - 32f;
                h1.AimTargetY = cy;
                if (_arenaMatch.FindBot(h1.Id) is { } hc) { hc.X = cx - 32f; hc.Y = cy - 68f; hc.AimAngle = MathF.PI * 0.5f; }
            }
        }
        else
        {
            // Piggy Hunter view: local player IS Piggy in bloody butcher outfit with knife,
            // seeing ALL living Hunted survivors + their sweeping flashlight beams + pistol fire in the dark!
            var placements = new (float dx, float dy, Facing face, float aimDx, float aimDy, bool fire)[]
            {
                (96f, -12f, Facing.West, -80f, 10f, true),
                (-102f, 36f, Facing.East, 85f, -24f, false),
                (18f, -72f, Facing.South, 45f, 80f, false),
                (-74f, -54f, Facing.South, -18f, 90f, true)
            };
            for (int i = 0; i < Math.Min(_arenaBotNpcs.Count, placements.Length); i++)
            {
                var (dx, dy, face, adx, ady, fire) = placements[i];
                var h = _arenaBotNpcs[i];
                float hx = cx + dx;
                float hy = cy + dy;
                h.X = hx - Npc.BodyWidth * 0.5f;
                h.Y = hy - Npc.BodyHeight;
                h.Facing = face;
                h.AimTargetX = hx + adx;
                h.AimTargetY = hy + ady;
                if (_arenaMatch.FindBot(h.Id) is { } hc)
                {
                    hc.X = hx;
                    hc.Y = hy;
                    hc.AimAngle = MathF.Atan2(ady, adx);
                }
                if (fire)
                    world.ArenaCombat.FireNpc(h, hx + adx, hy + ady, world.Map, "pistol");
            }
        }

        world.ArenaCombat.Step(0.025f, world.Map, world.VisibleNpcs, world.Player);
        world.Combat.FinishFrame(0.025f, world.Player);
        world.TickBodies(0.016f, _arenaBotNpcs);
    }
}
