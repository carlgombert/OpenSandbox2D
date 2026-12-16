namespace OpenSandbox2D.Cutscene;

/// <summary>
/// Pure C# cutscene state machine (no MonoGame types). Runs sequential and parallel steps,
/// manages fades, letterbox bars, camera overrides, props, banners, dead-NPC dialogue fallbacks,
/// and state-preserving skips.
/// </summary>
public sealed class CutsceneRunner
{
    private const float LetterboxSpeed = 3.5f;

    private readonly List<CutsceneEvent> _events = new();
    private readonly Dictionary<string, CutscenePropState> _props = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CutscenePropState> _propOrder = new();
    private readonly Dictionary<string, CutsceneActorState> _actors = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CutsceneActorState> _actorOrder = new();

    private SequenceRuntime? _root;

    // Where this cutscene last put the player / each NPC. Events reach the world only after Advance
    // returns, so a move that starts in the same tick as a load_map or another move must not ask the
    // world (it would still see the old map or the old spot).
    private (float X, float Y)? _playerHint;
    private readonly Dictionary<string, (float X, float Y)> _npcHints = new(StringComparer.OrdinalIgnoreCase);
    private string? _currentMapId;
    private float _elapsed;

    public CutsceneScript? Script { get; private set; }
    public bool Active => _root is not null && !Finished;
    public bool Finished { get; private set; }
    public bool Skipped { get; private set; }
    public float ElapsedSeconds => _elapsed;

    public float FadeAlpha { get; private set; }
    public float LetterboxProgress { get; private set; }
    public bool HasCameraOverride { get; private set; }
    public float CameraTileX { get; private set; }
    public float CameraTileY { get; private set; }
    public bool PlayerHidden { get; private set; }
    public string? BannerTitle { get; private set; }

    /// <summary>Current camera jitter in pixels (0 when not shaking). See <see cref="ShakeOffset"/>.</summary>
    public float ShakeIntensity => _shakeLeft > 0f && _shakeDuration > 0f ? _shakePeak * (_shakeLeft / _shakeDuration) : 0f;

    /// <summary>Palette colour name of the current flash, and its opacity (0 when none).</summary>
    public string FlashColor { get; private set; } = "white";
    public float FlashAlpha => _flashLeft > 0f && _flashDuration > 0f ? _flashPeak * (_flashLeft / _flashDuration) : 0f;

    private float _shakePeak, _shakeLeft, _shakeDuration;
    private float _flashPeak, _flashLeft, _flashDuration;

    /// <summary>Deterministic jitter for the camera this frame, in pixels.</summary>
    public (float X, float Y) ShakeOffset()
    {
        var a = ShakeIntensity;
        if (a <= 0.01f)
            return (0f, 0f);
        return (MathF.Sin(_elapsed * 71f) * a, MathF.Cos(_elapsed * 89f + 1.3f) * a * 0.8f);
    }
    public string? BannerSubtitle { get; private set; }
    public CutsceneLineState? ActiveLine { get; private set; }
    public IReadOnlyList<CutscenePropState> Props => _propOrder;
    public IReadOnlyList<CutsceneActorState> Actors => _actorOrder;

    public Func<string, bool>? IsNpcDead { get; set; }
    public Func<(float X, float Y)>? GetPlayerTile { get; set; }
    public Func<string, (float X, float Y)?>? GetNpcTile { get; set; }
    public Func<string>? GetCurrentMapId { get; set; }

    /// <summary>
    /// Optional A* pathfinder: (mapId, fromX, fromY, toX, toY, allowBlockedGoal) -> tile waypoints.
    /// </summary>
    public Func<string, float, float, float, float, bool, IReadOnlyList<(float X, float Y)>?>? FindPath { get; set; }

    /// <summary>Story flags, for <see cref="IfFlagStep"/>. Without it every flag reads false.</summary>
    public Func<string, bool>? HasFlag { get; set; }

    /// <summary>True while the host shows a dialogue opened by a <see cref="DialogueStep"/>.</summary>
    public Func<bool>? IsDialogueOpen { get; set; }

    /// <summary>
    /// Starts a script. <paramref name="seamless"/> keeps the letterbox fully in, for a cutscene that
    /// follows straight on from another one (the bars would otherwise pop out and back in).
    /// </summary>
    public void Start(CutsceneScript script, bool seamless = false)
    {
        Script = script ?? throw new ArgumentNullException(nameof(script));
        _events.Clear();
        _props.Clear();
        _propOrder.Clear();
        _actors.Clear();
        _actorOrder.Clear();
        _playerHint = null;
        _npcHints.Clear();
        _currentMapId = GetCurrentMapId?.Invoke();
        _elapsed = 0f;
        Finished = false;
        Skipped = false;
        FadeAlpha = 0f;
        LetterboxProgress = seamless && script.ShowLetterbox ? 1f : 0f;
        HasCameraOverride = false;
        CameraTileX = 0f;
        CameraTileY = 0f;
        PlayerHidden = false;
        BannerTitle = null;
        BannerSubtitle = null;
        ActiveLine = null;
        _shakeLeft = _flashLeft = 0f;

        if (script.Steps.Count == 0)
        {
            _root = null;
            Finished = true;
            return;
        }

        _root = new SequenceRuntime(this, script.Steps);
    }

    public IReadOnlyList<CutsceneEvent> DrainEvents()
    {
        if (_events.Count == 0)
            return Array.Empty<CutsceneEvent>();
        var copy = _events.ToArray();
        _events.Clear();
        return copy;
    }

    public void Advance(float dt, bool confirmPressed = false, bool skipPressed = false)
    {
        if (!Active || Script is null || _root is null)
            return;

        if (skipPressed && Script.Skippable)
        {
            Skip();
            return;
        }

        var safeDt = Math.Max(0f, dt);
        _elapsed += safeDt;
        _shakeLeft = MathF.Max(0f, _shakeLeft - safeDt);
        _flashLeft = MathF.Max(0f, _flashLeft - safeDt);

        if (Script.ShowLetterbox)
            LetterboxProgress = Math.Clamp(LetterboxProgress + safeDt * LetterboxSpeed, 0f, 1f);
        else
            LetterboxProgress = 0f;

        // Reset velocities each tick; active MoveProp steps populate current velocity.
        for (var i = 0; i < _propOrder.Count; i++)
        {
            _propOrder[i].VelocityX = 0f;
            _propOrder[i].VelocityY = 0f;
        }

        // Actors stand still unless a MoveActor step walks them this tick.
        for (var i = 0; i < _actorOrder.Count; i++)
            _actorOrder[i].Moving = false;

        var done = _root.Tick(safeDt, confirmPressed);
        if (done)
            FinishClean();
    }

    /// <summary>Deterministic helper for unit tests and headless screenshot captures.</summary>
    public void AdvanceFixed(float totalSeconds, float stepDt = 1f / 60f)
    {
        var remaining = Math.Max(0f, totalSeconds);
        while (remaining > 0f && Active)
        {
            var dt = Math.Min(stepDt, remaining);
            Advance(dt);
            remaining -= dt;
        }
    }

    public void Skip()
    {
        if (!Active || Script is null || _root is null)
            return;

        var remaining = new List<CutsceneStep>();
        _root.CollectRemainingSteps(remaining);

        // Apply all state-mutating steps so skipping never breaks quest flags, items, or map travel.
        LoadMapStep? lastMap = null;
        MovePlayerStep? lastPlayerMove = null;
        SetTimeStep? lastTime = null;
        // flags this skip sets count for the branches after them
        var setHere = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var step in FlattenSteps(remaining, f => setHere.TryGetValue(f, out var v) ? v : HasFlag?.Invoke(f) ?? false))
        {
            if (step is SetFlagStep sf)
                setHere[sf.Flag] = sf.Value;
            switch (step)
            {
                case LoadMapStep map:
                    lastMap = map;
                    break;
                case SetFlagStep flag:
                    _events.Add(new CutsceneFlagEvent(flag.Flag, flag.Value));
                    break;
                case GiveItemStep item:
                    _events.Add(new CutsceneItemEvent(item.ItemId, item.Count));
                    break;
                case MovePlayerStep move:
                    lastPlayerMove = move;
                    break;
                case SetTimeStep time:
                    lastTime = time;
                    break;
            }
        }

        if (lastTime is not null)
            _events.Add(new CutsceneTimeEvent(lastTime.Hour, lastTime.Day, lastTime.Next));
        if (lastMap is not null)
            _events.Add(new CutsceneMapEvent(lastMap.MapId, lastMap.SpawnX, lastMap.SpawnY));
        if (lastPlayerMove is not null)
            _events.Add(new CutscenePlayerMoveEvent(lastPlayerMove.ToTileX, lastPlayerMove.ToTileY, lastPlayerMove.Facing, Moving: false));

        Skipped = true;
        FinishClean();
    }

    private void FinishClean()
    {
        _root = null;
        Finished = true;
        FadeAlpha = 0f;
        LetterboxProgress = 0f;
        HasCameraOverride = false;
        PlayerHidden = false;
        BannerTitle = null;
        BannerSubtitle = null;
        ActiveLine = null;
        _props.Clear();
        _propOrder.Clear();
        _actors.Clear();
        _actorOrder.Clear();
    }

    private static IEnumerable<CutsceneStep> FlattenSteps(IEnumerable<CutsceneStep> steps, Func<string, bool> flag)
    {
        foreach (var s in steps)
        {
            switch (s)
            {
                case SequenceStep seq:
                    foreach (var inner in FlattenSteps(seq.Steps, flag))
                        yield return inner;
                    break;
                case ParallelStep par:
                    foreach (var inner in FlattenSteps(par.Branches, flag))
                        yield return inner;
                    break;
                case IfFlagStep cond:
                    foreach (var inner in FlattenSteps(flag(cond.Flag) == cond.Value ? cond.Steps : cond.Else, flag))
                        yield return inner;
                    break;
                default:
                    yield return s;
                    break;
            }
        }
    }

    private IStepRuntime CreateRuntime(CutsceneStep step) => step switch
    {
        SequenceStep seq => new SequenceRuntime(this, seq.Steps),
        IfFlagStep cond => new SequenceRuntime(this, (HasFlag?.Invoke(cond.Flag) ?? false) == cond.Value ? cond.Steps : cond.Else),
        ParallelStep par => new ParallelRuntime(this, par.Branches),
        WaitStep wait => new WaitRuntime(wait.DurationSeconds),
        ShakeStep shake => new InstantRuntime(() =>
        {
            _shakePeak = MathF.Max(0f, shake.Intensity);
            _shakeDuration = _shakeLeft = MathF.Max(0.01f, shake.DurationSeconds);
        }),
        FlashStep flash => new InstantRuntime(() =>
        {
            FlashColor = flash.Color;
            _flashPeak = Math.Clamp(flash.Alpha, 0f, 1f);
            _flashDuration = _flashLeft = MathF.Max(0.01f, flash.DurationSeconds);
        }),
        FadeStep fade => new FadeRuntime(this, fade),
        CameraStep cam => new CameraRuntime(this, cam),
        ReleaseCameraStep => new InstantRuntime(() => HasCameraOverride = false),
        LoadMapStep map => new InstantRuntime(() =>
        {
            if (map.HidePlayer.HasValue)
                PlayerHidden = map.HidePlayer.Value;
            _props.Clear();
            _propOrder.Clear();
            _actors.Clear();
            _actorOrder.Clear();
            _npcHints.Clear();
            _currentMapId = map.MapId;
            _playerHint = map.SpawnX is { } sx && map.SpawnY is { } sy ? (sx, sy) : null;
            _events.Add(new CutsceneMapEvent(map.MapId, map.SpawnX, map.SpawnY));
        }),
        BannerStep banner => new BannerRuntime(this, banner),
        SayStep say => new SayRuntime(this, say),
        SpawnPropStep spawn => new InstantRuntime(() => SpawnProp(spawn)),
        MovePropStep move => new MovePropRuntime(this, move),
        DespawnPropStep despawn => new InstantRuntime(() => DespawnProp(despawn.ActorId)),
        HidePlayerStep hide => new InstantRuntime(() => PlayerHidden = hide.Hidden),
        MovePlayerStep movePlayer => new MovePlayerRuntime(this, movePlayer),
        MoveNpcStep moveNpc => new MoveNpcRuntime(this, moveNpc),
        PlaySfxStep sfx => new InstantRuntime(() => _events.Add(new CutsceneSfxEvent(sfx.SfxId, sfx.Volume, sfx.Pitch))),
        SetFlagStep flag => new InstantRuntime(() => _events.Add(new CutsceneFlagEvent(flag.Flag, flag.Value))),
        NpcGunStep gun => new InstantRuntime(() => _events.Add(new CutsceneNpcGunEvent(gun.NpcId, gun.Drawn, gun.AimNpc, gun.AimTileX, gun.AimTileY))),
        ShootStep shot => new InstantRuntime(() => _events.Add(new CutsceneShootEvent(shot.FromNpc, shot.TargetNpc, shot.WeaponId, shot.Zone))),
        MusicStep music => new InstantRuntime(() => _events.Add(new CutsceneMusicEvent(music.Volume, music.FadeSeconds))),
        GiveItemStep item => new InstantRuntime(() => _events.Add(new CutsceneItemEvent(item.ItemId, item.Count))),
        SetTimeStep time => new InstantRuntime(() => _events.Add(new CutsceneTimeEvent(time.Hour, time.Day, time.Next))),
        FacePlayerStep face => new InstantRuntime(() => FacePlayer(face.Facing)),
        SetPropStep set => new InstantRuntime(() => SetProp(set)),
        SpawnActorStep spawn => new InstantRuntime(() => SpawnActor(spawn)),
        MoveActorStep move => new MoveActorRuntime(this, move),
        FaceActorStep face => new InstantRuntime(() =>
        {
            if (_actors.TryGetValue(face.ActorId, out var a))
                a.Facing = face.Facing;
        }),
        DespawnActorStep despawn => new InstantRuntime(() => DespawnActor(despawn.ActorId)),
        DialogueStep talk => new DialogueRuntime(this, talk),
        _ => new InstantRuntime(() => { })
    };

    private (float X, float Y)? PlayerTile() => _playerHint ?? GetPlayerTile?.Invoke();

    private (float X, float Y)? NpcTile(string npcId) =>
        _npcHints.TryGetValue(npcId, out var hint) ? hint : GetNpcTile?.Invoke(npcId);

    private IReadOnlyList<(float X, float Y)>? QueryPath(float fromX, float fromY, float toX, float toY, bool allowBlockedGoal)
    {
        if (FindPath is null)
            return null;
        var mapId = _currentMapId ?? GetCurrentMapId?.Invoke();
        return string.IsNullOrWhiteSpace(mapId)
            ? null
            : FindPath(mapId, fromX, fromY, toX, toY, allowBlockedGoal);
    }

    private void EmitPlayerMove(float x, float y, string? facing, bool moving)
    {
        _playerHint = (x, y);
        var ev = new CutscenePlayerMoveEvent(x, y, facing, moving);
        // If two move steps chain in the same tick, keep the latest move state so leg animation does not reset to idle.
        for (var i = _events.Count - 1; i >= 0; i--)
        {
            if (_events[i] is CutscenePlayerMoveEvent)
            {
                _events[i] = ev;
                return;
            }
        }

        _events.Add(ev);
    }

    private void EmitNpcMove(string npcId, float x, float y, string? facing, bool moving)
    {
        _npcHints[npcId] = (x, y);
        var ev = new CutsceneNpcMoveEvent(npcId, x, y, facing, moving);
        for (var i = _events.Count - 1; i >= 0; i--)
        {
            if (_events[i] is CutsceneNpcMoveEvent prev &&
                string.Equals(prev.NpcId, npcId, StringComparison.OrdinalIgnoreCase))
            {
                _events[i] = ev;
                return;
            }
        }

        _events.Add(ev);
    }

    private void FacePlayer(string facing)
    {
        if (PlayerTile() is not { } p)
            return;
        EmitPlayerMove(p.X, p.Y, facing, moving: false);
    }

    private void SetProp(SetPropStep step)
    {
        if (!_props.TryGetValue(step.ActorId, out var prop))
            return;
        if (step.EmitSmoke is { } smoke)
            prop.EmitSmoke = smoke;
        if (step.HeadlightDir is { } dir)
            prop.HeadlightDir = dir;
    }

    private void SpawnActor(SpawnActorStep step)
    {
        DespawnActor(step.ActorId);
        // Standing in for a real person who has died: they are not there, and later steps on this actor do nothing.
        if (step.StandsInFor is { } npcId && IsNpcDead is not null && IsNpcDead(npcId))
            return;
        var actor = new CutsceneActorState(step.ActorId, step.SpriteId, step.TileX, step.TileY, step.Facing)
        {
            NpcId = step.StandsInFor
        };
        _actors[step.ActorId] = actor;
        _actorOrder.Add(actor);
    }

    private void DespawnActor(string actorId)
    {
        if (_actors.Remove(actorId, out var existing))
            _actorOrder.Remove(existing);
    }

    private void SpawnProp(SpawnPropStep step)
    {
        DespawnProp(step.ActorId);
        var prop = new CutscenePropState(
            step.ActorId,
            step.SpriteId,
            step.TileX,
            step.TileY,
            step.FlipX,
            step.SortOffsetY,
            step.EmitSmoke,
            step.SmokeOffsetX,
            step.SmokeOffsetY,
            step.HeadlightDir);
        _props[step.ActorId] = prop;
        _propOrder.Add(prop);
    }

    private void DespawnProp(string actorId)
    {
        if (_props.Remove(actorId, out var existing))
            _propOrder.Remove(existing);
    }

    private interface IStepRuntime
    {
        /// <summary>Advances the step; returns true once complete.</summary>
        bool Tick(float dt, bool confirmPressed);
        void CollectRemainingSteps(List<CutsceneStep> output);
    }

    private sealed class InstantRuntime : IStepRuntime
    {
        private readonly Action _action;
        private bool _ran;

        public InstantRuntime(Action action) => _action = action;

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_ran)
            {
                _ran = true;
                _action();
            }

            return true;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }

    private sealed class WaitRuntime : IStepRuntime
    {
        private readonly float _duration;
        private float _t;

        public WaitRuntime(float duration) => _duration = Math.Max(0f, duration);

        public bool Tick(float dt, bool confirmPressed)
        {
            _t += dt;
            return _t >= _duration;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }

    private sealed class FadeRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly FadeStep _step;
        private float _startAlpha;
        private float _t;
        private bool _started;

        public FadeRuntime(CutsceneRunner owner, FadeStep step)
        {
            _owner = owner;
            _step = step;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_started)
            {
                _started = true;
                _startAlpha = _owner.FadeAlpha;
            }

            var target = Math.Clamp(_step.TargetAlpha, 0f, 1f);
            if (_step.DurationSeconds <= 0.0001f)
            {
                _owner.FadeAlpha = target;
                return true;
            }

            _t += dt;
            var u = Math.Clamp(_t / _step.DurationSeconds, 0f, 1f);
            _owner.FadeAlpha = _startAlpha + (target - _startAlpha) * u;
            return _t >= _step.DurationSeconds;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }

    private sealed class CameraRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly CameraStep _step;
        private float _startX;
        private float _startY;
        private float _t;
        private bool _started;

        public CameraRuntime(CutsceneRunner owner, CameraStep step)
        {
            _owner = owner;
            _step = step;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_started)
            {
                _started = true;
                if (_owner.HasCameraOverride)
                {
                    _startX = _owner.CameraTileX;
                    _startY = _owner.CameraTileY;
                }
                else if (_owner.PlayerTile() is { } p)
                {
                    _startX = p.X;
                    _startY = p.Y;
                }
                else
                {
                    _startX = _step.TileX;
                    _startY = _step.TileY;
                }

                _owner.HasCameraOverride = true;
            }

            if (_step.DurationSeconds <= 0.0001f)
            {
                _owner.CameraTileX = _step.TileX;
                _owner.CameraTileY = _step.TileY;
                return true;
            }

            _t += dt;
            var u = CutsceneEaseMath.Eval(_step.Ease, _t / _step.DurationSeconds);
            _owner.CameraTileX = _startX + (_step.TileX - _startX) * u;
            _owner.CameraTileY = _startY + (_step.TileY - _startY) * u;
            return _t >= _step.DurationSeconds;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }

    private sealed class BannerRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly BannerStep _step;
        private float _t;
        private bool _started;

        public BannerRuntime(CutsceneRunner owner, BannerStep step)
        {
            _owner = owner;
            _step = step;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_started)
            {
                _started = true;
                if (string.IsNullOrWhiteSpace(_step.Title))
                {
                    _owner.BannerTitle = null;
                    _owner.BannerSubtitle = null;
                    return true;
                }

                _owner.BannerTitle = _step.Title;
                _owner.BannerSubtitle = string.IsNullOrWhiteSpace(_step.Subtitle) ? null : _step.Subtitle;
            }

            if (_step.DurationSeconds <= 0f)
                return true;

            _t += dt;
            if (_t >= _step.DurationSeconds)
            {
                _owner.BannerTitle = null;
                _owner.BannerSubtitle = null;
                return true;
            }

            return false;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }

    private sealed class SayRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly SayStep _step;
        private float _t;
        private bool _started;

        public SayRuntime(CutsceneRunner owner, SayStep step)
        {
            _owner = owner;
            _step = step;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_started)
            {
                _started = true;
                var useFallback = _owner.IsNpcDead is not null &&
                                  !string.IsNullOrWhiteSpace(_step.SpeakerId) &&
                                  _owner.IsNpcDead(_step.SpeakerId) &&
                                  !string.IsNullOrWhiteSpace(_step.FallbackTextEn);

                if (useFallback)
                {
                    _owner.ActiveLine = new CutsceneLineState(
                        _step.FallbackSpeakerId ?? "",
                        _step.FallbackSpeakerName ?? "",
                        _step.FallbackTextEn!,
                        _step.FallbackPortrait);
                }
                else
                {
                    _owner.ActiveLine = new CutsceneLineState(
                        _step.SpeakerId,
                        _step.SpeakerName,
                        _step.TextEn,
                        _step.Portrait);
                }

                // Do not immediately consume a confirm press from the exact frame the line appeared.
                return false;
            }

            _t += dt;
            var autoDone = _step.AutoSeconds > 0f && _t >= _step.AutoSeconds;
            if (confirmPressed || autoDone)
            {
                _owner.ActiveLine = null;
                return true;
            }

            return false;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }

    private sealed class MovePropRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly MovePropStep _step;
        private float _startX;
        private float _startY;
        private float _t;
        private bool _started;

        public MovePropRuntime(CutsceneRunner owner, MovePropStep step)
        {
            _owner = owner;
            _step = step;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_owner._props.TryGetValue(_step.ActorId, out var prop))
                return true;

            if (!_started)
            {
                _started = true;
                _startX = prop.TileX;
                _startY = prop.TileY;
            }

            if (_step.DurationSeconds <= 0.0001f)
            {
                prop.TileX = _step.ToTileX;
                prop.TileY = _step.ToTileY;
                if (_step.DespawnAtEnd)
                    _owner.DespawnProp(_step.ActorId);
                return true;
            }

            var prevX = prop.TileX;
            var prevY = prop.TileY;
            _t += dt;
            var u = CutsceneEaseMath.Eval(_step.Ease, _t / _step.DurationSeconds);
            prop.TileX = _startX + (_step.ToTileX - _startX) * u;
            prop.TileY = _startY + (_step.ToTileY - _startY) * u;
            if (dt > 0.0001f)
            {
                prop.VelocityX = (prop.TileX - prevX) / dt;
                prop.VelocityY = (prop.TileY - prevY) / dt;
            }

            if (_t >= _step.DurationSeconds)
            {
                prop.TileX = _step.ToTileX;
                prop.TileY = _step.ToTileY;
                if (_step.DespawnAtEnd)
                    _owner.DespawnProp(_step.ActorId);
                return true;
            }

            return false;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }

    private sealed class MovePlayerRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly MovePlayerStep _step;
        private readonly CutscenePathWalker _walker = new();
        private bool _started;

        public MovePlayerRuntime(CutsceneRunner owner, MovePlayerStep step)
        {
            _owner = owner;
            _step = step;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_started)
            {
                _started = true;
                float startX;
                float startY;
                if (_step.FromTileX.HasValue && _step.FromTileY.HasValue)
                {
                    startX = _step.FromTileX.Value;
                    startY = _step.FromTileY.Value;
                }
                else if (_owner.PlayerTile() is { } p)
                {
                    startX = p.X;
                    startY = p.Y;
                }
                else
                {
                    startX = _step.ToTileX;
                    startY = _step.ToTileY;
                }

                _walker.Init(
                    startX,
                    startY,
                    _step.ToTileX,
                    _step.ToTileY,
                    _step.DurationSeconds,
                    _step.Facing,
                    _step.Pace,
                    _step.Direct,
                    allowBlockedGoal: false,
                    _owner.QueryPath);
            }

            var done = _walker.Step(dt);
            _owner.EmitPlayerMove(_walker.X, _walker.Y, _walker.Facing, moving: !done);
            return done;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) => output.Add(_step);
    }

    private sealed class MoveNpcRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly MoveNpcStep _step;
        private readonly CutscenePathWalker _walker = new();
        private bool _started;
        private bool _missing;

        public MoveNpcRuntime(CutsceneRunner owner, MoveNpcStep step)
        {
            _owner = owner;
            _step = step;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_started)
            {
                _started = true;
                if (_owner.IsNpcDead is not null && _owner.IsNpcDead(_step.NpcId))
                {
                    _missing = true;
                    return true;
                }

                var pos = _owner.NpcTile(_step.NpcId);
                if (pos is null)
                {
                    _missing = true;
                    return true;
                }

                _walker.Init(
                    pos.Value.X,
                    pos.Value.Y,
                    _step.ToTileX,
                    _step.ToTileY,
                    _step.DurationSeconds,
                    _step.Facing,
                    _step.Pace,
                    _step.Direct,
                    allowBlockedGoal: false,
                    _owner.QueryPath);
            }

            if (_missing)
                return true;

            var done = _walker.Step(dt);
            _owner.EmitNpcMove(_step.NpcId, _walker.X, _walker.Y, _walker.Facing, moving: !done);
            return done;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }

    private sealed class SequenceRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly IReadOnlyList<CutsceneStep> _steps;
        private int _index;
        private IStepRuntime? _current;

        public SequenceRuntime(CutsceneRunner owner, IReadOnlyList<CutsceneStep> steps)
        {
            _owner = owner;
            _steps = steps;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            // Chain instant steps in the same frame so setup steps (LoadMap + Camera + SpawnProp + Banner)
            // all take effect cleanly without 1-frame flickers.
            var remainingDt = dt;
            var first = true;
            while (_index < _steps.Count)
            {
                _current ??= _owner.CreateRuntime(_steps[_index]);
                var done = _current.Tick(first ? remainingDt : 0f, first && confirmPressed);
                first = false;
                if (!done)
                    return false;

                _current = null;
                _index++;
            }

            return true;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output)
        {
            _current?.CollectRemainingSteps(output);
            var start = _current is not null ? _index + 1 : _index;
            for (var i = start; i < _steps.Count; i++)
                output.Add(_steps[i]);
        }
    }

    private sealed class ParallelRuntime : IStepRuntime
    {
        private readonly List<(IStepRuntime Runtime, bool Done)> _branches = new();

        public ParallelRuntime(CutsceneRunner owner, IReadOnlyList<CutsceneStep> branches)
        {
            foreach (var b in branches)
                _branches.Add((owner.CreateRuntime(b), false));
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            var allDone = true;
            for (var i = 0; i < _branches.Count; i++)
            {
                if (_branches[i].Done)
                    continue;
                var done = _branches[i].Runtime.Tick(dt, confirmPressed);
                if (done)
                    _branches[i] = (_branches[i].Runtime, true);
                else
                    allDone = false;
            }

            return allDone;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output)
        {
            foreach (var (runtime, done) in _branches)
            {
                if (!done)
                    runtime.CollectRemainingSteps(output);
            }
        }
    }

    private sealed class MoveActorRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly MoveActorStep _step;
        private readonly CutscenePathWalker _walker = new();
        private bool _started;

        public MoveActorRuntime(CutsceneRunner owner, MoveActorStep step)
        {
            _owner = owner;
            _step = step;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_owner._actors.TryGetValue(_step.ActorId, out var actor))
                return true;

            if (!_started)
            {
                _started = true;
                _walker.Init(
                    actor.TileX,
                    actor.TileY,
                    _step.ToTileX,
                    _step.ToTileY,
                    _step.DurationSeconds,
                    _step.Facing,
                    _step.Pace,
                    _step.Direct,
                    allowBlockedGoal: _step.DespawnAtEnd,
                    _owner.QueryPath);
            }

            var done = _walker.Step(dt);
            actor.TileX = _walker.X;
            actor.TileY = _walker.Y;
            actor.Moving = !done;
            actor.Facing = _walker.Facing;
            if (done && _step.DespawnAtEnd)
                _owner.DespawnActor(_step.ActorId);
            return done;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }

    private sealed class DialogueRuntime : IStepRuntime
    {
        private readonly CutsceneRunner _owner;
        private readonly DialogueStep _step;
        private bool _started;

        public DialogueRuntime(CutsceneRunner owner, DialogueStep step)
        {
            _owner = owner;
            _step = step;
        }

        public bool Tick(float dt, bool confirmPressed)
        {
            if (!_started)
            {
                _started = true;
                _owner._events.Add(new CutsceneDialogueEvent(_step.DialogueId, _step.NpcId));
                // The host opens the dialogue when it drains events; check from the next tick on.
                return _owner.IsDialogueOpen is null;
            }

            return _owner.IsDialogueOpen?.Invoke() != true;
        }

        public void CollectRemainingSteps(List<CutsceneStep> output) { }
    }
}
