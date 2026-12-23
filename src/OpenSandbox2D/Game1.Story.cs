using OpenSandbox2D.Aquarium;
using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Factory;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Story;
using OpenSandbox2D.World.Critters;
using OpenSandbox2D.Ui;

namespace OpenSandbox2D;

/// <summary>
/// Story glue: the <see cref="StoryDirector"/> (missions + beats) reads the world through
/// <see cref="StoryState"/>, and its results become cutscenes, items and HUD toasts here.
/// The rules live in Story/ and content/story; see docs/missions.md.
/// </summary>
public partial class Game1
{
    private StoryDirector _story = new(Array.Empty<MissionDef>(), Array.Empty<StoryBeat>());
    private StoryDirector _freePlayStory = new(Array.Empty<MissionDef>(), Array.Empty<StoryBeat>());
    private StoryState _storyState = null!;

    /// <summary>
    /// Story or free play, chosen at New game and kept in the save. Free play runs only content marked
    /// <c>"freePlay": true</c> (side jobs like Carl's Leg Day), and none of it during LAN co-op.
    /// </summary>
    private GameMode _mode = GameMode.Story;

    /// <summary>Story spots and door locks (content/story/spots.json, locks.json).</summary>
    private StoryWorld _storyWorld = StoryWorld.Empty;
    private StoryWorld _freePlayWorld = StoryWorld.Empty;

    /// <summary>The missions and beats this save runs: all of them in story, the free-play slice otherwise.</summary>
    private StoryDirector Director => _mode == GameMode.Story ? _story : _freePlayStory;

    /// <summary>The spots and locks this save uses.</summary>
    private StoryWorld SpotsNow => _mode == GameMode.Story ? _storyWorld : _freePlayWorld;

    /// <summary>Story content runs: always in story, in free play unless a LAN game is on.</summary>
    private bool StoryRuns => _mode == GameMode.Story || !LanActive;
    private StoryProps _storyProps = StoryProps.Empty;
    private StoryPresence _storyPresence = StoryPresence.Empty;
    private OpenSandbox2D.Combat.Encounters.EncounterCatalog _encounters = OpenSandbox2D.Combat.Encounters.EncounterCatalog.Empty;
    private CasingCatalog _casing = CasingCatalog.Empty;
    private CritterCatalog _critters = CritterCatalog.Empty;

    private void LoadStory()
    {
        _storyState = new StoryState(this);
        _cutscene.IsDialogueOpen = () => _dialogue.IsActive;
        _cutscene.HasFlag = f => _storyState?.HasFlag(f) ?? false;
        var storyDir = Path.Combine(_repoRoot, "content", "story");
        _story = StoryLoader.LoadFromDirectory(storyDir);
        _freePlayStory = _story.FreePlayOnly();
        _storyWorld = StoryWorld.LoadFromDirectory(storyDir);
        _freePlayWorld = _storyWorld.FreePlayOnly();
        LoadMinigameCatalogs(Path.Combine(_repoRoot, "content"));
        _storyProps = StoryProps.LoadFromFile(Path.Combine(storyDir, "props.json"));
        _storyPresence = StoryPresence.LoadFromFile(Path.Combine(storyDir, "presence.json"));
        LoadStoryDeaths(storyDir);
        _storyWalks = StoryWalks.LoadFromFile(Path.Combine(storyDir, "walks.json"), id =>
            _npcs.FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase)) is { } n ? (n.SpriteId, n.NameEn) : null);
        _encounters = OpenSandbox2D.Combat.Encounters.EncounterCatalog.LoadFromFile(Path.Combine(_repoRoot, "content", "data", "encounters.json"));
        _casing = CasingCatalog.LoadFromFile(Path.Combine(_repoRoot, "content", "data", "casing.json"));
        _critters = CritterCatalog.LoadFromFile(Path.Combine(_repoRoot, "content", "data", "critters.json"));
        LoadStacks();
        _events.Subscribe<StorySpotRequest>(OnStorySpot);
        _events.Subscribe<FactoryShiftSettledEvent>(OnFactoryShiftSettled);
        _events.Subscribe<AquariumDefenseCompletedEvent>(OnAquariumDefenseCompleted);
        _events.Subscribe<FishCaughtEvent>(OnFishCaught);
        _events.Subscribe<FishSoldEvent>(OnFishSold);
        _factory.StoryMinimumPay = () =>
            _mode == GameMode.Story &&
            _storyState is not null &&
            _storyState.HasFlag("out_of_coal_seen") &&
            !_storyState.HasFlag("first_shift_done")
                ? 40
                : 0;
        foreach (var spot in _storyWorld.Spots)
        {
            if (spot.Cutscene is { } cut && !_cutscenes.TryGet(cut, out _))
                _log.Error($"Story spot '{spot.Id}' names a missing cutscene '{cut}'");
        }

        foreach (var beat in _story.Beats)
        {
            if (beat.Cutscene is { } id && !_cutscenes.TryGet(id, out _))
                _log.Error($"Story beat '{beat.Id}' names a missing cutscene '{id}'");
        }

        _log.Info($"Story: {_story.Missions.Count} missions, {_story.Beats.Count} beats, " +
                  $"{_storyWorld.Spots.Count} spots, {_storyWorld.Locks.Count} locks " +
                  $"(free play: {_freePlayStory.Missions.Count} missions, {_freePlayStory.Beats.Count} beats, {_freePlayWorld.Spots.Count} spots)");
    }

    /// <summary>Per-frame check while the player is free to walk around.</summary>
    private void RunStoryIfFree()
    {
        if (_console.IsOpen || _gameHud.IsBagOpen || _wardrobe.IsOpen)
            return;
        if (_scenes.Current is not WorldScene { HasEscapeModal: false, IsCasinoOpen: false })
            return;
        RunStory(seamless: false);
    }

    /// <summary>
    /// Advance missions, then fire at most one beat. <paramref name="seamless"/> is true straight after
    /// a cutscene ends, so a follow-on cutscene keeps the letterbox in.
    /// </summary>
    private void RunStory(bool seamless)
    {
        if (!StoryRuns || _scenes.Current is not WorldScene || _cutscene.Active || _dialogue.IsActive)
            return;

        var update = Director.Update(_storyState);
        foreach (var notice in update.Notices)
            ShowStoryNotice(notice);
        ApplyStoryEffects(update.HostEffects, seamless);
        if (_cutscene.Active)
            return;

        var beat = Director.NextBeat(_storyState, out var effects);
        if (beat is not null)
        {
            _log.Info($"Story beat -> {beat.Id}");
            ApplyStoryEffects(effects, seamless);
            if (beat.Cutscene is { } id && !_cutscene.Active)
                StartStoryCutscene(id, seamless);
            return;
        }

        if (_mode == GameMode.Story &&
            _storyState.HasFlag("aquarium_battle_pending") &&
            !_storyState.HasFlag("aquarium_waves_cleared") &&
            _scenes.Current is WorldScene aq &&
            string.Equals(aq.Map.Id, AquariumDefense.AquariumMapId, StringComparison.OrdinalIgnoreCase) &&
            !aq.IsAquariumDefenseActive)
        {
            aq.StartAquariumDefense();
        }
    }

    private void OnFactoryShiftSettled(FactoryShiftSettledEvent e)
    {
        if (_mode != GameMode.Story || _storyState is null)
            return;
        if (_storyState.HasFlag("out_of_coal_seen") &&
            !_storyState.HasFlag("first_shift_done") &&
            e.Reason != ShiftEndReason.WalkedOff)
        {
            _storyState.SetFlag("first_shift_done");
        }
    }

    private void OnAquariumDefenseCompleted(AquariumDefenseCompletedEvent _)
    {
        if (_mode != GameMode.Story || _storyState is null)
            return;
        _storyState.SetFlag("aquarium_waves_cleared");
        _storyState.ClearFlag("aquarium_battle_pending");
        RunStory(seamless: false);
    }

    private void OnFishCaught(FishCaughtEvent e)
    {
        if (_mode != GameMode.Story || _storyState is null || e.Junk)
            return;
        if (_storyState.HasFlag("beach_fishing_intro_done") && !_storyState.HasFlag("beach_fish_caught_3"))
        {
            var count = _dialogueContext.GetStat("mission_fish_caught") + 1;
            _dialogueContext.SetStat("mission_fish_caught", count);
            _gameHud.Toast(new HudToast($"Fish for Peter: {Math.Min(count, 3)}/3", "ui_bag"));
            if (count >= 3)
            {
                if (_scenes.Current is WorldScene world)
                    world.StopFishing();
                _storyState.SetFlag("beach_fish_caught_3");
            }
        }
    }

    private void OnFishSold(FishSoldEvent e)
    {
        if (_mode != GameMode.Story || _storyState is null)
            return;
        if (_storyState.HasFlag("beach_three_fish_seen") && !_storyState.HasFlag("fish_sold_aquarium"))
        {
            var sold = _dialogueContext.GetStat("mission_fish_sold") + e.FishCount;
            _dialogueContext.SetStat("mission_fish_sold", sold);
            if (sold >= 3 || (sold >= 1 && FishBuyer.InventoryOffers(_inventory, _items).Count == 0))
            {
                if (_scenes.Current is WorldScene world)
                    world.CloseFishBuyer();
                _storyState.SetFlag("fish_sold_aquarium");
            }
        }
    }

    /// <summary>Hooks a new world scene up to the story: its spots, locked doors, broken exhibits, and train stops.</summary>
    private void WireStoryWorld(WorldScene world)
    {
        var mapId = world.Map.Id;
        WireBusinessWorld(world);
        world.StorySpots = () => !StoryRuns
            ? Array.Empty<WorldSpot>()
            : SpotsNow.Shown(_storyState).Select(s => new WorldSpot(s.Id, s.X, s.Y, s.Radius, s.PromptEn)).ToList();
        world.StoryPropsKey = () => StoryRuns && _storyState is not null ? _storyProps.Signature(mapId, _storyState, _mode == GameMode.Story) : "";
        world.StoryPropsApply = objects => StoryRuns && _storyState is not null
            ? _storyProps.Apply(mapId, objects, _storyState, _mode == GameMode.Story)
            : objects;
        IStoryState? StoryNow() => StoryRuns ? _storyState : null;
        world.StoryNpcPresent = id => _storyPresence.IsPresent(id, StoryNow(), _mode == GameMode.Story);
        world.StoryPresenceKey = ids => _storyPresence.Signature(ids, StoryNow(), _mode == GameMode.Story);
        world.RefreshVisibleNpcs();
        world.RefreshStoryProps();
        world.StoryHolds = c => _storyState is not null && c.Evaluate(_storyState);
        world.EncounterFor = () => EncounterFor(mapId);
        world.WalkFor = () => StoryRuns && _storyState is not null ? _storyWalks.ActiveFor(mapId, _storyState, _mode == GameMode.Story) : null;
        world.WalkProgress = _walkProgress;
        world.CasingFor = () => StoryRuns && _storyState is not null ? _casing.ActiveFor(mapId, _storyState, _mode == GameMode.Story) : null;
        world.CasingNoteTaken = n => _storyState is not null && _storyState.HasFlag(n.Flag);
        world.CasingNoteDone = n => _storyState?.SetFlag(n.Flag);
        world.CasingCaught = def => ApplyMinigameEffects(def.OnCaught);
        world.CasingFinished = def => ApplyMinigameEffects(def.OnDone);
        world.FlockFor = () => StoryRuns && _storyState is not null ? _critters.ActiveFor(mapId, _storyState, _mode == GameMode.Story) : null;
        world.EncounterWon = def =>
        {
            _log.Info($"Encounter won: {def.Id}");
            _storyState.SetFlag(def.DoneFlag);
            ApplyMinigameEffects(def.OnClear);
        };
        world.EncounterGroupCleared = (def, group) => _storyState?.SetFlag(def.GroupClearFlag(group));
        world.EncounterGroupRoused = (def, group) => _storyState?.SetFlag(def.GroupRousedFlag(group));
        world.RunStoryEffects = effects => ApplyMinigameEffects(effects);
        world.DoorLockText = (x, y) => StoryRuns ? SpotsNow.LockedText(mapId, x, y, _storyState) : null;
        world.PropSwap = id =>
            string.Equals(id, "aq_tank_fishpeople", StringComparison.OrdinalIgnoreCase) &&
            _mode == GameMode.Story &&
            _storyState is not null &&
            _storyState.HasFlag("aquarium_glass_broken")
                ? "aq_tank_fishpeople_broken"
                : id;
        world.CanSellFish = () =>
            _mode == GameMode.FreePlay ||
            (_storyState is not null && _storyState.HasFlag("aquarium_fish_buyer_open"));
        world.StationOpen = station =>
            _mode == GameMode.FreePlay ||
            _storyState is null ||
            station.Requires.Evaluate(_storyState);
        world.FareOverride = (line, baseFare) =>
            _mode == GameMode.Story &&
            string.Equals(line.Id, OpenSandbox2D.Travel.TrainLine.DefaultId, StringComparison.OrdinalIgnoreCase) &&
            _storyState is not null &&
            _storyState.HasFlag("train_finalized")
                ? 0
                : baseFare;
        world.TrainsShutNotice = () =>
            _mode == GameMode.Story &&
            _storyState is not null &&
            _storyState.HasFlag("out_of_coal_seen") &&
            !_storyState.HasFlag("train_finalized")
                ? "Kiosk shut. Card in the window: ZERO KILOGRAMS OF COAL. NO DEPARTURES. - P."
                : "Kiosk shut. Card in the window: NO DEPARTURES UNTIL THE 6:40 IS REPAIRED. - P.";
    }

    private void OnStorySpot(StorySpotRequest request)
    {
        if (!StoryRuns || _cutscene.Active || _dialogue.IsActive)
            return;
        var spot = SpotsNow.Spots.FirstOrDefault(s => s.Id == request.SpotId);
        if (spot is null || !spot.IsShown(_storyState))
            return;

        if (StoryWorld.Use(spot, _storyState, out var effects) is { } blocked)
        {
            if (_scenes.Current is WorldScene world)
                world.ShowNotice(blocked);
            _log.Info($"Story spot {spot.Id}: blocked");
            return;
        }

        _log.Info($"Story spot {spot.Id}: used");
        // A spot with a cutscene shows its text after the scene would be lost, so text is for spots without one.
        if (spot.TextEn.Length > 0 && spot.Cutscene is null && _scenes.Current is WorldScene reader)
            reader.ShowReading(spot.TextEn);
        else
            _sfx?.Play(WorldSfx.PaperOpen, 0.7f);
        ApplyStoryEffects(effects, seamless: false);
    }

    private void ApplyStoryEffects(IEnumerable<StoryEffect> effects, bool seamless)
    {
        foreach (var e in effects)
        {
            switch (e)
            {
                case GiveItemEffect give:
                    _dialogueContext.GiveItem(give.ItemId, give.Count);
                    break;
                case TakeItemEffect take:
                    _dialogueContext.TryTakeItem(take.ItemId, take.Count);
                    break;
                case ToastEffect toast:
                    _gameHud.Toast(new HudToast(toast.TextEn));
                    break;
                case CutsceneEffect cut when !_cutscene.Active:
                    StartStoryCutscene(cut.CutsceneId, seamless);
                    break;
                case GiveCashEffect cash:
                    _wallet.Add(cash.Amount);
                    _gameHud.Toast(new HudToast($"+${cash.Amount}", "ui_coin"));
                    _sfx?.Play(WorldSfx.CoinPickup);
                    break;
                case TakeCashEffect cash:
                    _wallet.TrySpend(Math.Min(cash.Amount, _wallet.Balance));
                    break;
                case NoticeEffect notice when _scenes.Current is WorldScene noticeWorld:
                    noticeWorld.ShowNotice(notice.TextEn);
                    break;
                case SleepEffect when _scenes.Current is WorldScene sleeper:
                    sleeper.BeginSleep();
                    break;
                case MinigameEffect game:
                    StartMinigame(game.GameId);
                    break;
                case OpenDialogueEffect talk:
                    OnStartDialogue(new StartDialogueRequest(talk.DialogueId, "", talk.SpeakerEn, talk.ColorKey, talk.PortraitStem));
                    break;
                case CashInEffect loot:
                {
                    var n = _inventory.GetCount(loot.ItemId);
                    if (n > 0 && _inventory.TryTake(loot.ItemId, n) && loot.Each > 0)
                    {
                        _wallet.Add(n * loot.Each);
                        _gameHud.Toast(new HudToast($"+${n * loot.Each}", "ui_coin"));
                        _sfx?.Play(WorldSfx.CoinPickup);
                    }

                    break;
                }
                case ResetMapNpcsEffect reset:
                {
                    var n = _npcWorld.ResetMapNpcs(reset.MapId, _clock.Hour, _storyState);
                    _log.Info($"Story reset {n} NPC(s) in {reset.MapId}");
                    if (_scenes.Current is WorldScene rw &&
                        string.Equals(rw.Map.Id, reset.MapId, StringComparison.OrdinalIgnoreCase))
                        rw.RefreshVisibleNpcs();
                    break;
                }
            }
        }
    }

    private void StartStoryCutscene(string id, bool seamless)
    {
        if (_cutscenes.TryGet(id, out var script))
            StartCutscene(script, seamless);
        else
            _log.Error($"Story cutscene not found: '{id}'");
    }

    private void ShowStoryNotice(StoryNotice notice)
    {
        switch (notice)
        {
            case MissionStartedNotice started:
                _gameHud.Toast(new HudToast($"New task: {started.Mission.TitleEn}", "ui_bag"));
                _sfx?.Play(WorldSfx.PaperOpen);
                _log.Info($"Mission started: {started.Mission.Id}");
                break;
            case ObjectiveDoneNotice done:
                _log.Info($"Objective done: {done.Mission.Id}.{done.Objective.Id}");
                break;
            case MissionCompletedNotice completed:
                _gameHud.Toast(new HudToast($"Done: {completed.Mission.TitleEn}", "ui_coin"));
                _sfx?.Play(WorldSfx.PaperClose);
                _log.Info($"Mission done: {completed.Mission.Id}");
                _events.Publish(new MissionCompletedEvent(completed.Mission.Id));
                break;
        }
    }

    /// <summary>Free play outside LAN: the journal offers to play missions with a <c>replay</c> again.</summary>
    private bool CanReplayMissions => _mode == GameMode.FreePlay && !LanActive;

    /// <summary>The journal's Play / Replay button: reset the mission, start it, and let the story take it from here.</summary>
    private void ReplayMission(string missionId)
    {
        if (!CanReplayMissions || _cutscene.Active || _dialogue.IsActive)
            return;
        if (Director.Find(missionId) is not { } mission || !StoryDirector.CanReplay(mission, _storyState))
            return;

        var update = Director.Replay(mission, _storyState);
        _log.Info($"Mission replay: {mission.Id}");
        _gameHud.Toast(new HudToast($"Replaying: {mission.TitleEn}", "ui_bag"));
        ApplyStoryEffects(update.HostEffects, seamless: false);
    }

    /// <summary>HUD tracker line for the mission the player last touched.</summary>
    private HudState WithMissionTracker(HudState state)
    {
        if (!StoryRuns || !state.Visible || _storyState is null || Director.Tracked(_storyState) is not { } mission)
            return state;
        var next = StoryDirector.OpenObjectives(mission, _storyState);
        if (next.Count == 0)
            return state;
        var callout = _cutscene.Active || _scenes.Current is WorldScene { IsMinigameOpen: true } ? null : next[0].CalloutEn;
        return WithObjectiveMarker(state with
        {
            TrackerTitleEn = mission.TitleEn,
            TrackerObjectiveEn = next[0].TextEn,
            ObjectiveCalloutEn = callout,
            ObjectiveCalloutSeconds = next[0].CalloutSeconds
        }, mission);
    }

    /// <summary>Cutscene events that reach outside the scene: clock jumps and in-cutscene dialogue.</summary>
    private void ApplyStoryCutsceneEvent(CutsceneEvent ev)
    {
        switch (ev)
        {
            case CutsceneTimeEvent time:
                var day = time.Day ?? (time.Next && time.Hour <= _clock.Hour ? _clock.Day + 1 : _clock.Day);
                _clock.Restore(day, time.Hour);
                _npcWorld.SnapToSchedules(_clock.Hour, _storyState);
                SyncLightingFromClock();
                break;
            case CutsceneDialogueEvent talk:
                var npc = _npcs.FirstOrDefault(n => string.Equals(n.Id, talk.NpcId, StringComparison.OrdinalIgnoreCase));
                if (npc is null)
                {
                    _log.Error($"Cutscene dialogue: unknown npc '{talk.NpcId}'");
                    break;
                }

                OnStartDialogue(new StartDialogueRequest(talk.DialogueId, npc.NameRu, npc.NameEn, npc.ColorKey, npc.PortraitStem));
                break;
        }
    }

    /// <summary>Console: <c>story</c> lists missions; <c>story flag|unflag X</c>; <c>story beat ID</c> replays a beat's cutscene.</summary>
    private string OnConsoleStory(string[] args)
    {
        if (args.Length >= 2 && args[0] is "flag" or "unflag")
        {
            if (args[0] == "flag")
                _storyState.SetFlag(args[1]);
            else
                _storyState.ClearFlag(args[1]);
            return $"{args[0]} {args[1]}";
        }

        if (args.Length >= 2 && args[0] == "beat")
        {
            var beat = _story.Beats.FirstOrDefault(b => b.Id == args[1]);
            if (beat?.Cutscene is not { } id)
                return $"no beat with a cutscene: {args[1]}";
            StartStoryCutscene(id, seamless: false);
            return $"beat {beat.Id} -> {id}";
        }

        var lines = _story.Missions.Select(m =>
        {
            var state = StoryDirector.IsDone(m, _storyState) ? "done" : StoryDirector.IsActive(m, _storyState) ? "active" : "-";
            var next = StoryDirector.OpenObjectives(m, _storyState).FirstOrDefault()?.Id ?? "";
            return $"{m.Id}:{state}{(state == "active" ? $"({next})" : "")}";
        });
        return string.Join("  ", lines);
    }

    private sealed class StoryState : IStoryState
    {
        private readonly Game1 _g;

        public StoryState(Game1 game) => _g = game;

        public bool HasFlag(string flag) => _g._dialogueContext.HasFlag(flag);
        public void SetFlag(string flag) => _g._dialogueContext.SetFlag(flag);
        public void ClearFlag(string flag) => _g._dialogueContext.ClearFlag(flag);
        public IEnumerable<string> Flags => _g._dialogueContext.Flags;
        public bool HasItem(string itemId, int minCount = 1) => _g._dialogueContext.HasItem(itemId, minCount);
        public string HeldItem => _g._scenes.Current is WorldScene w ? w.HeldItemId : "";
        public string MapId => _g._scenes.Current is WorldScene w ? w.Map.Id : "";
        public int Day => _g._clock.Day;
        public float Hour => _g._clock.Hour;

        public bool IsNpcDead(string npcId) =>
            _g._npcs.Any(n => string.Equals(n.Id, npcId, StringComparison.OrdinalIgnoreCase) && n.IsDead);

        public float PlayerTileX => _g._scenes.Current is WorldScene w
            ? (w.Player.X + Entities.Player.BodyWidth / 2f) / w.Map.TileSize
            : -1000f;

        public float PlayerTileY => _g._scenes.Current is WorldScene w
            ? (w.Player.Y + Entities.Player.BodyHeight / 2f) / w.Map.TileSize
            : -1000f;

        public int Cash => _g._wallet.Balance;
        public int GetStat(string statId) => _g._dialogueContext.GetStat(statId);

        public void AddStat(string statId, int delta) =>
            _g._dialogueContext.SetStat(statId, _g._dialogueContext.GetStat(statId) + delta);
    }

    /// <summary>The story fight that should be running on <paramref name="mapId"/> now, if any.</summary>
    private OpenSandbox2D.Combat.Encounters.EncounterDef? EncounterFor(string mapId)
    {
        if (!StoryRuns || _storyState is null)
            return null;
        foreach (var def in _encounters.All)
        {
            if (!string.Equals(def.Map, mapId, StringComparison.OrdinalIgnoreCase) || _storyState.HasFlag(def.DoneFlag))
                continue;
            if (_mode != GameMode.Story && !def.FreePlay)
                continue;
            if (!def.When.Evaluate(_storyState))
                continue;
            if (def.EndWhen is { } end && end.Evaluate(_storyState))
            {
                _log.Info($"Encounter ended: {def.Id}");
                _storyState.SetFlag(def.DoneFlag);
                ApplyMinigameEffects(def.OnClear);
                continue;
            }

            return def;
        }

        return null;
    }
}
