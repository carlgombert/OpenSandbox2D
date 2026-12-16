using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Combat.Encounters;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Story;
using OpenSandbox2D.Ui;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Scenes;

/// <summary>Story fights (content/data/encounters.json): who is shooting, the drill, checkpoints after going down.</summary>
public sealed partial class WorldScene
{
    private EncounterRun? _encounterRun;
    private float _encounterCheck;
    private float _drillSfxTimer;
    private bool _nearDrill;

    /// <summary>The encounter that should be running on this map now (story decides), or null.</summary>
    public Func<EncounterDef?>? EncounterFor { get; set; }

    /// <summary>Evaluates a story condition (group triggers, the drill's start).</summary>
    public Func<StoryCondition, bool>? StoryHolds { get; set; }

    /// <summary>The encounter was won (all groups down): set its flag and run its effects.</summary>
    public Action<EncounterDef>? EncounterWon { get; set; }

    /// <summary>One group of the encounter is down: set its clear flag.</summary>
    public Action<EncounterDef, string>? EncounterGroupCleared { get; set; }

    /// <summary>A calm group woke up and is fighting now: set its roused flag.</summary>
    public Action<EncounterDef, string>? EncounterGroupRoused { get; set; }

    /// <summary>Runs story effects for the world (the drill's onDone).</summary>
    public Action<IReadOnlyList<StoryEffect>>? RunStoryEffects { get; set; }

    public bool IsEncounterActive => _encounterRun is { Active: true };
    private bool IsEncounterPlayerDown => _encounterRun is { Active: true, IsPlayerDown: true };

    private bool IsHiddenByEncounter(string npcId) => _encounterRun is { Active: true } run && run.Hides(npcId);

    private void UpdateEncounter(float dt)
    {
        _encounterCheck -= dt;
        if (_encounterCheck <= 0f)
            SyncEncounter();

        if (_encounterRun is not { Active: true } run)
            return;

        var shots = run.Update(dt, _map, _player, _npcWorld, c => StoryHolds?.Invoke(c) ?? false, out var drill);
        RefreshVisibleNpcs();
        foreach (var shot in shots)
        {
            var shooter = _npcs.FirstOrDefault(n => string.Equals(n.Id, shot.NpcId, StringComparison.OrdinalIgnoreCase));
            if (shooter is not null)
                _combat.FireNpc(shooter, shot);
        }

        while (run.TakeClearedGroup() is { } cleared)
            EncounterGroupCleared?.Invoke(run.Def, cleared);
        while (run.TakeRousedGroup() is { } roused)
            EncounterGroupRoused?.Invoke(run.Def, roused);
        while (run.TakeToast() is { } toast)
            _events.Publish(new HudToast(toast, "ui_badge"));
        while (run.TakeBark() is { } bark)
        {
            if (_npcWorld.GetAgent(bark.NpcId) is { } agent)
                agent.Brain.ActiveBark = new NpcBark(bark.Text, BarkKind.Panic, 2.4f);
        }

        PlayDrillSound(run, drill, dt);
        if (run.TakeDrillDone() && run.Def.Drill is { } d)
            RunStoryEffects?.Invoke(d.OnDone);

        if (run.TakeRespawnReady())
        {
            var (cx, cy) = run.Checkpoint;
            var (rx, ry) = Collision.ResolveWalkableSpawn(_map, (int)cx, (int)cy);
            _player.SetPosition(
                rx * _map.TileSize + (_map.TileSize - Player.BodyWidth) / 2f,
                ry * _map.TileSize + (_map.TileSize - Player.BodyHeight) / 2f);
            _player.Health.ReviveFull();
            _footsteps.Reset();
            _events.Publish(new HudToast("Back on your feet. Keep moving.", "ui_badge"));
        }

        if (run.TakeVictory())
        {
            if (_player.Health.IsDead)
                _player.Health.ReviveFull();
            var def = run.Def;
            run.ReleaseAllies(_npcWorld);
            _encounterRun = null;
            RefreshVisibleNpcs();
            EncounterWon?.Invoke(def);
        }
    }

    /// <summary>Harness: start the fight and the lead walk the story wants here, and let them spawn their people.</summary>
    public void DebugSyncStory(float seconds = 4f)
    {
        SyncEncounter();
        SyncWalk();
        for (var t = 0f; t < seconds; t += 0.05f)
        {
            UpdateEncounter(0.05f);
            UpdateWalk(0.05f);
        }

        RefreshVisibleNpcs();
    }

    /// <summary>Starts or stops the fight the story wants on this map now.</summary>
    private void SyncEncounter()
    {
        _encounterCheck = 0.25f;
        var want = EncounterFor?.Invoke();
        if (_encounterRun is not null && (want is null || !string.Equals(want.Id, _encounterRun.Def.Id, StringComparison.OrdinalIgnoreCase)))
            StopEncounter();
        if (_encounterRun is null && want is not null && string.Equals(want.Map, _map.Id, StringComparison.OrdinalIgnoreCase))
        {
            _encounterRun = new EncounterRun(want, seed: want.Id.GetHashCode() & 0xffff);
            _encounterRun.Start(_map, _npcWorld, _player.X, _player.Y);
            _encounterRun.PlaceCalmGroups(_map, _npcWorld, _player.X, _player.Y, c => StoryHolds?.Invoke(c) ?? false);
            RefreshVisibleNpcs();
        }
    }

    private void PlayDrillSound(EncounterRun run, DrillEvent ev, float dt)
    {
        switch (ev)
        {
            case DrillEvent.Snapped:
                _sfx?.Play("drill_snap");
                break;
            case DrillEvent.Mounted:
                _sfx?.Play("engine_cough", 0.5f, 0.4f);
                break;
            case DrillEvent.Through:
                _sfx?.Play("safe_open");
                break;
        }

        if (!run.DrillMounted || run.DrillDone || run.DrillSnapped)
            return;
        _drillSfxTimer -= dt;
        if (_drillSfxTimer > 0f)
            return;
        _drillSfxTimer = 0.38f;
        var near = run.Def.Drill is { } d ? DistanceTiles(d.X, d.Y) : 99f;
        var vol = Math.Clamp(1.1f - near / 18f, 0.08f, 0.9f);
        _sfx?.Play("drill_whine", vol, -0.2f + run.DrillHeat01 * 0.5f);
        if (run.DrillHeat01 > 0.8f)
            _sfx?.Play("keypad_error", vol * 0.5f, 0.6f);
    }

    private float DistanceTiles(float tx, float ty)
    {
        var ts = _map.TileSize;
        var px = (_player.X + Player.BodyWidth / 2f) / ts;
        var py = (_player.Y + Player.BodyHeight / 2f) / ts;
        var dx = px - (tx + 0.5f);
        var dy = py - (ty + 0.5f);
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private bool FindNearDrill() =>
        _encounterRun is { Active: true, DrillMounted: true, DrillDone: false } run && run.Def.Drill is { } d && DistanceTiles(d.X, d.Y) <= 1.8f;

    /// <summary>Action key at the drill: wet the bit, or thread a new one after it snapped.</summary>
    private bool TryUseDrill()
    {
        if (!_nearDrill || _encounterRun is not { } run)
            return false;
        if (run.DrillSnapped)
        {
            _sfx?.Play("reload_in", 0.8f, -0.2f + run.DrillRefit01 * 0.5f);
            if (run.RefitDrillTap())
                _events.Publish(new HudToast("New bit in. Drilling.", "ui_badge"));
        }
        else if (run.WetDrill())
        {
            _sfx?.Play("water_hiss", 0.7f);
        }

        return true;
    }

    private string DrillPrompt() =>
        _encounterRun is { DrillSnapped: true } ? "Thread a new bit (tap)" : "Wet the bit";

    private void StopEncounter()
    {
        _encounterRun?.Stop(_npcWorld);
        _encounterRun = null;
        RefreshVisibleNpcs();
    }

    private HudState WithEncounterHud(HudState state)
    {
        if (_encounterRun is not { Active: true } run)
            return state;
        var notice = run.IsPlayerDown ? $"DOWN — back up in {MathF.Ceiling(run.RespawnTimer):0}" : null;
        return state with
        {
            EncounterActive = true,
            EncounterTitleEn = run.Def.TitleEn,
            EncounterLeft = run.LivingEnemies,
            EncounterNotice = notice,
            DrillShown = run.DrillMounted && !run.DrillDone,
            DrillProgress01 = run.DrillProgress01,
            DrillHeat01 = run.DrillHeat01,
            DrillSnapped = run.DrillSnapped,
            DrillRefit01 = run.DrillRefit01
        };
    }
}
