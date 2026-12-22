using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Story;
using OpenSandbox2D.Ui;

namespace OpenSandbox2D;

/// <summary>
/// Host glue for the wanted-level &amp; Militsiya system: loads <c>police.json</c>, ticks <see cref="PoliceSystem"/>,
/// routes audio/toasts/detention, populates MapScreen police radar, and handles the <c>wanted</c> debug command.
/// </summary>
public partial class Game1
{
    private PoliceConfig _policeConfig = PoliceConfig.Default();
    private PoliceSystem _police = new();
    private bool _freePlayPolice = true;
    private bool _lanHostPolice = true;

    /// <summary>Whether police are active right now (always off in Story mode; host-owned in LAN).</summary>
    public bool PoliceEnabled =>
        IsLanGuest ? _lanHostPolice : _mode == GameMode.FreePlay && _freePlayPolice;

    /// <summary>Only solo or LAN-host Free Play sessions can toggle police live.</summary>
    public bool CanTogglePolice => InGame && _mode == GameMode.FreePlay && !IsLanGuest;

    private void SyncPoliceEnabled()
    {
        if (_npcWorld is not null)
            _police.SetEnabled(PoliceEnabled, _npcWorld);
        else
            _police.Enabled = PoliceEnabled;
    }

    public void SetFreePlayPolice(bool enabled)
    {
        if (IsLanGuest)
            return;

        var changed = _freePlayPolice != enabled || _police.Enabled != (_mode == GameMode.FreePlay && enabled);
        _freePlayPolice = enabled;
        _settings.FreePlayPolice = enabled;
        try
        {
            _settings.Save(_settingsPath);
        }
        catch (IOException ex)
        {
            _log.Error($"Settings save failed: {ex.Message}");
        }

        if (_mode != GameMode.FreePlay)
            return;

        SyncPoliceEnabled();
        if (IsLanHost)
            BroadcastPoliceRule();
        if (changed && _scenes.Current is WorldScene)
            _gameHud.Toast(new HudToast(enabled ? "Police enabled" : "Police disabled", "ui_badge"));
        _log.Info($"Police: {(enabled ? "enabled" : "disabled")} in free play");
    }

    private void LoadPolice()
    {
        var path = Path.Combine(_dataDir, "police.json");
        _policeConfig = File.Exists(path) ? PoliceConfig.LoadFromFile(path) : PoliceConfig.Default();
        _police = new PoliceSystem(_policeConfig) { CrimesIgnored = PoliceHeldByStory };
        _events.Subscribe<DetentionRequest>(OnDetention);
        _log.Info($"Police: {_policeConfig.Tiers.Count} tiers, {_policeConfig.Archetypes.Count} archetypes");
    }

    /// <summary>An active mission with <c>"noPolice"</c> for this map keeps the police out (Leg Day in the rec).</summary>
    private bool PoliceHeldByStory(int playerId, string mapId) =>
        StoryRuns && _storyState is not null &&
        Director.Missions.Any(m => m.HoldsPolice(mapId) && StoryDirector.IsActive(m, _storyState));

    private void TickPolice(in WorldPerceptionFrame frame, float dt)
    {
        if (!_police.Enabled || _scenes.Current is not WorldScene world)
            return;
        // Solo: the militia waits while you're in a cutscene or being detained. A LAN host keeps it running for the
        // guests' chases; the host is left out of the perception frame meanwhile, so its own chase waits.
        if ((_cutscene.Active || world.IsDetained) && !IsLanHost)
            return;

        _police.Tick(in frame, _npcWorld, LookupMap, dt);
        var events = _police.DrainEvents();
        if (events.Count == 0)
            return;

        var st = _police.GetState(world.Player.PlayerId);
        foreach (var ev in events)
        {
            // LAN: an event about a guest is that guest's to hear and act on (an arrest must not detain the host).
            if (ev.PlayerId != world.Player.PlayerId)
            {
                ForwardPoliceEvent(ev);
                continue;
            }

            HandlePoliceEvent(ev, world, st);
        }
    }

    /// <summary>Sound, toast and detention for one police event about the player at this keyboard.</summary>
    private void HandlePoliceEvent(PoliceEvent ev, WorldScene world, WantedState st)
    {
        _events.Publish(ev);   // achievements and game stats listen for the local player's chases
        switch (ev.Kind)
        {
            case PoliceEventKind.WitnessStarted:
                _sfx?.Play(WorldSfx.UiError, 0.55f);
                _log.Info($"Police: witness {ev.NpcId} reporting {ev.TextEn ?? "a crime"} on {ev.MapId}");
                break;

            case PoliceEventKind.CrimeReported:
                _log.Info($"Police: crime reported against player {ev.PlayerId}: {ev.TextEn} on {ev.MapId} at {ev.X:0},{ev.Y:0}");
                break;

            case PoliceEventKind.StarRaised:
                _sfx?.Play(WorldSfx.WantedUp, 0.85f);
                if (ev.Stars >= 3)
                    _sfx?.Play(WorldSfx.PoliceSiren, 0.55f);
                else if (ev.Stars == 1)
                    _sfx?.Play(WorldSfx.PoliceWhistle, 0.72f);
                var starWord = ev.Stars == 1 ? "1 star" : $"{ev.Stars} stars";
                _gameHud.Toast(new HudToast($"Wanted ({starWord}) · {ev.TextEn}", "ui_badge"));
                _log.Info($"Police: player {ev.PlayerId} wanted {ev.Stars}* ({ev.TextEn}) on {ev.MapId}");
                if (ev.Stars >= 3)
                    _events.Publish(new MarketGameEvent("police_wanted", ev.MapId, Strength: ev.Stars >= 4 ? 1.4 : 1.0));
                break;

            case PoliceEventKind.StarDropped:
                _sfx?.Play(WorldSfx.WantedClear, 0.6f);
                _log.Info($"Police: player {ev.PlayerId} dropped to {ev.Stars}★");
                break;

            case PoliceEventKind.EvadeStarted:
                _sfx?.Play(WorldSfx.PoliceRadio, 0.5f);
                break;

            case PoliceEventKind.SpottedAgain:
                _sfx?.Play(ev.Stars >= 3 ? WorldSfx.PoliceSiren : WorldSfx.PoliceWhistle, 0.62f);
                break;

            case PoliceEventKind.Escaped:
                _sfx?.Play(WorldSfx.WantedClear, 0.85f);
                if (!string.IsNullOrWhiteSpace(ev.TextEn))
                    _gameHud.Toast(new HudToast(ev.TextEn, "ui_badge"));
                _log.Info($"Police: player {ev.PlayerId} evaded pursuit");
                break;

            case PoliceEventKind.OfficerDispatched:
                if (ev.Stars >= 3 && st.SirenTimer <= 0f)
                {
                    _sfx?.Play(WorldSfx.PoliceSiren, 0.45f);
                    st.SirenTimer = 11f;
                }
                else if (st.RadioChatterTimer <= 0f)
                {
                    _sfx?.Play(WorldSfx.PoliceRadio, 0.48f);
                    st.RadioChatterTimer = 6f;
                }
                _log.Info($"Police: dispatched {ev.NpcId} on {ev.MapId}");
                break;

            case PoliceEventKind.OfficerBreached:
                _sfx?.Play(WorldSfx.DoorOpen, 0.8f);
                _sfx?.Play(WorldSfx.PoliceWhistle, 0.68f);
                _log.Info($"Police: {ev.NpcId} breached into {ev.MapId}");
                break;

            case PoliceEventKind.ArrestWarning:
                _sfx?.Play(WorldSfx.PoliceWhistle, 0.8f);
                break;

            case PoliceEventKind.Arrested:
            case PoliceEventKind.Surrendered:
                CloseDesktopIfOpen();
                if (_dialogue.IsActive)
                    _dialogue.Stop();
                if (_gameHud.IsBagOpen)
                    DropFromBag(_gameHud.CloseBag());
                if (_wardrobe.IsOpen)
                    _wardrobe.Close();
                _sfx?.Play(WorldSfx.PoliceCuffs, 0.9f);
                world.StartDetention(ev.Stars, ev.Fine, surrendered: ev.Kind == PoliceEventKind.Surrendered);
                _log.Info($"Police: player {ev.PlayerId} {(ev.Kind == PoliceEventKind.Surrendered ? "surrendered" : "arrested")} ({ev.Stars}*, fine ${ev.Fine})");
                break;

            case PoliceEventKind.DisguiseHelped:
                _sfx?.Play(WorldSfx.WantedClear, 0.7f);
                if (!string.IsNullOrWhiteSpace(ev.TextEn))
                    _gameHud.Toast(new HudToast(ev.TextEn, "ui_badge"));
                break;
        }
    }

    private void OnDetention(DetentionRequest req)
    {
        if (_dialogue.IsActive)
            _dialogue.Stop();

        var paid = Math.Min(_wallet.Balance, Math.Max(0, req.Fine));
        if (paid > 0)
            _wallet.TrySpend(paid);

        if (IsLanGuest)
        {
            // World time and the town's NPCs are the host's: the guest just loses its own copy of the warrant.
            _police.ResetAll(_npcWorld);
        }
        else
        {
            var hoursSpent = 2f + Math.Min(3, Math.Max(1, req.Stars));
            _clock.AdvanceTo(_clock.Hour + hoursSpent);
            ResetLocalWarrant(req.PlayerId);
            _npcWorld.SnapToSchedules(_clock.Hour, _storyState);
            SyncLightingFromClock();
        }

        var spot = _policeConfig.ReleaseSpotFor(req.FromMapId);
        _fade = 1f;
        _events.Publish(new MapChangeRequest(spot.MapId, spot.TileX, spot.TileY));

        var verb = req.Surrendered ? "Surrendered" : "Detained";
        var toast = paid > 0
            ? $"{verb} · Fined ${paid:N0} · Released at {spot.PlaceNameEn}"
            : $"{verb} · Warning filed · Released at {spot.PlaceNameEn}";
        _gameHud.Toast(new HudToast(toast, "ui_badge"));
        _log.Info($"Police detention resolved: paid=${paid}, release={spot.MapId}({spot.TileX},{spot.TileY})");
    }

    private void OnWardrobeLookChanged(int playerId)
    {
        if (!_police.Enabled)
            return;
        if (IsLanGuest)
        {
            _netClient?.Send(new Net.PoliceRequestMessage(LocalNetId, Net.PoliceRequestKind.LookChanged));
            return;
        }

        _police.NotifyAppearanceChanged(playerId);
    }

    private void PopulateMapPoliceRadar(WorldScene world, List<MapPoliceBlip> blips, out MapSearchZone? searchZone)
    {
        searchZone = null;
        if (!_police.Enabled)
            return;
        var map = world.Map;
        var ts = map.TileSize;
        var st = _police.GetState(world.Player.PlayerId);

        if (st.IsWanted && string.Equals(st.LastKnownMapId, map.Id, StringComparison.OrdinalIgnoreCase))
        {
            searchZone = new MapSearchZone(
                st.LastKnownX / ts,
                st.LastKnownY / ts,
                RadiusTiles: st.Phase == WantedPhase.Active ? 5.5f : 8.5f);
        }

        foreach (var npc in _npcWorld.OnMap(map.Id))
        {
            if (npc.IsDead || !_police.IsLawEnforcement(npc))
                continue;
            var alerted = npc.Alerted || st.IsWanted;
            if (!st.IsWanted && !npc.IsPolice)
                continue;
            blips.Add(new MapPoliceBlip(
                (npc.X + Npc.BodyWidth * 0.5f) / ts,
                (npc.Y + Npc.BodyHeight * 0.5f) / ts,
                npc.NameEn,
                alerted));
        }
    }

    private string? FormatWantedDebugLine()
    {
        if (!_police.Enabled)
            return null;
        var st = _police.GetState(0);
        if (!st.IsWanted && st.PendingWitnessCount == 0)
            return null;
        if (!st.IsWanted)
            return $"WITNESS:{st.PendingWitnessCount} CALL:{st.WitnessProgress01 * 100f:0}%";
        return $"WANTED:{st.Stars}* {st.Phase} HEAT:{st.Heat:0} UNITS:{st.ActiveUnitCount} EVADE:{st.EvadeRemaining:0.0}s";
    }

    private string OnConsoleWanted(string[] args)
    {
        if (_scenes.Current is not WorldScene world)
            return "wanted: enter a world first";
        if (IsLanGuest)
            return "wanted: the host runs the militia in a LAN game";

        if (args.Length >= 1 && args[0].Equals("enable", StringComparison.OrdinalIgnoreCase))
        {
            if (_mode != GameMode.FreePlay)
                return "wanted: police are always off in story mode";
            SetFreePlayPolice(true);
            return "police enabled";
        }

        if (args.Length >= 1 && args[0].Equals("disable", StringComparison.OrdinalIgnoreCase))
        {
            if (_mode != GameMode.FreePlay)
                return "wanted: police are already off in story mode";
            SetFreePlayPolice(false);
            return "police disabled";
        }

        if (!_police.Enabled)
            return _mode == GameMode.Story
                ? "wanted: police are off in story mode"
                : "wanted: police are disabled (enable them in Pause, Settings, or 'wanted enable')";

        var pid = world.Player.PlayerId;
        var px = world.Player.X + Player.BodyWidth * 0.5f;
        var py = world.Player.Y + Player.BodyHeight * 0.5f;

        if (args.Length == 0)
        {
            var s = _police.GetState(pid);
            return $"wanted {s.Stars}* ({s.Phase}) heat={s.Heat:0} lethal={s.LethalAuthorized} units={s.ActiveUnitCount} evade={s.EvadeRemaining:0.1}s fine=${s.CurrentFine}";
        }

        var sub = args[0].ToLowerInvariant();
        if (sub is "clear" or "off" or "0")
        {
            _police.ClearPlayer(pid, _npcWorld, removeUnitsImmediately: false);
            return "wanted cleared";
        }

        if (sub == "bust")
        {
            var s = _police.GetState(pid);
            var stars = Math.Max(1, s.Stars);
            var fine = _policeConfig.TierFor(stars)?.FineAmount ?? 25;
            world.StartDetention(stars, fine, surrendered: false);
            return $"detaining player ({stars}*, fine ${fine})";
        }

        if (sub == "heat" && args.Length >= 2 && float.TryParse(args[1], out var heatAdd))
        {
            _police.AddHeat(pid, heatAdd, world.Map.Id, px, py, _npcWorld);
            var s = _police.GetState(pid);
            return $"wanted heat={s.Heat:0} ({s.Stars}*)";
        }

        if (int.TryParse(sub, out var targetStars) && targetStars is >= 1 and <= PoliceConfig.MaxStars)
        {
            _police.SetWantedStars(pid, targetStars, world.Map.Id, px, py, _npcWorld);
            var s = _police.GetState(pid);
            return $"wanted set to {s.Stars}* ({s.TitleEn})";
        }

        return "usage: wanted [0..5 | clear | heat <n> | bust | enable | disable]";
    }
}
