using FreeTown.Audio;
using FreeTown.Core;
using FreeTown.Cutscene;
using FreeTown.Scenes;
using FreeTown.Story;
using FreeTown.Ui;

namespace FreeTown;

/// <summary>
/// Story glue: the <see cref="StoryDirector"/> (missions + beats) reads the world through
/// <see cref="StoryState"/>, and its results become cutscenes, items and HUD toasts here.
/// The rules live in Story/ and content/story; see docs/missions.md.
/// </summary>
public partial class Game1
{
    private StoryDirector _story = new(Array.Empty<MissionDef>(), Array.Empty<StoryBeat>());
    private StoryState _storyState = null!;

    private void LoadStory()
    {
        _storyState = new StoryState(this);
        _cutscene.IsDialogueOpen = () => _dialogue.IsActive;
        _story = StoryLoader.LoadFromDirectory(Path.Combine(_repoRoot, "content", "story"));
        foreach (var beat in _story.Beats)
        {
            if (beat.Cutscene is { } id && !_cutscenes.TryGet(id, out _))
                _log.Error($"Story beat '{beat.Id}' names a missing cutscene '{id}'");
        }

        _log.Info($"Story: {_story.Missions.Count} missions, {_story.Beats.Count} beats");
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
        if (_scenes.Current is not WorldScene || _cutscene.Active || _dialogue.IsActive)
            return;

        var update = _story.Update(_storyState);
        foreach (var notice in update.Notices)
            ShowStoryNotice(notice);
        ApplyStoryEffects(update.HostEffects, seamless);
        if (_cutscene.Active)
            return;

        var beat = _story.NextBeat(_storyState, out var effects);
        if (beat is null)
            return;
        _log.Info($"Story beat -> {beat.Id}");
        ApplyStoryEffects(effects, seamless);
        if (beat.Cutscene is { } id && !_cutscene.Active)
            StartStoryCutscene(id, seamless);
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
                break;
        }
    }

    /// <summary>HUD tracker line for the mission the player last touched.</summary>
    private HudState WithMissionTracker(HudState state)
    {
        if (!state.Visible || _storyState is null || _story.Tracked(_storyState) is not { } mission)
            return state;
        var next = StoryDirector.OpenObjectives(mission, _storyState);
        return next.Count == 0
            ? state
            : state with { TrackerTitleEn = mission.TitleEn, TrackerObjectiveEn = next[0].TextEn };
    }

    /// <summary>Cutscene events that reach outside the scene: clock jumps and in-cutscene dialogue.</summary>
    private void ApplyStoryCutsceneEvent(CutsceneEvent ev)
    {
        switch (ev)
        {
            case CutsceneTimeEvent time:
                _clock.Restore(time.Day ?? _clock.Day, time.Hour);
                _npcWorld.SnapToSchedules(_clock.Hour);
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
        public bool HasItem(string itemId, int minCount = 1) => _g._dialogueContext.HasItem(itemId, minCount);
        public string MapId => _g._scenes.Current is WorldScene w ? w.Map.Id : "";
        public int Day => _g._clock.Day;
        public float Hour => _g._clock.Hour;

        public bool IsNpcDead(string npcId) =>
            _g._npcs.Any(n => string.Equals(n.Id, npcId, StringComparison.OrdinalIgnoreCase) && n.IsDead);
    }
}
