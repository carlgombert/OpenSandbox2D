using OpenSandbox2D.Seasons;

namespace OpenSandbox2D.Fishing;

public enum FishingPhase
{
    /// <summary>Rod out, waiting for the player to press and hold.</summary>
    Ready,
    /// <summary>Holding: the power meter sweeps up and down.</summary>
    Charging,
    /// <summary>Released: the bobber is in the air.</summary>
    Casting,
    /// <summary>Bobber floats; occasional nibbles.</summary>
    Waiting,
    /// <summary>A fish bites: press now to hook it.</summary>
    Bite,
    /// <summary>The catch-bar minigame.</summary>
    Reeling,
    /// <summary>Showing the outcome before the next cast.</summary>
    Result
}

public enum FishingOutcome
{
    None,
    Caught,
    /// <summary>The progress meter ran empty while reeling.</summary>
    Escaped,
    /// <summary>The bite window passed without a hook.</summary>
    Missed,
    /// <summary>The player pulled the line before anything bit.</summary>
    ReeledIn
}

/// <summary>One-shot moments for sound and effects.</summary>
public enum FishingCue
{
    Cast,
    Splash,
    Nibble,
    Bite,
    Hook,
    Caught,
    Escaped,
    Missed,
    ReelIn
}

/// <summary>
/// Cast → wait → bite → reel → result loop for one player at a fishing spot, driven by a single held button.
/// Host-side and pure: input is a bool per frame, randomness and the clock are injected.
/// </summary>
public sealed class FishingSession
{
    private readonly FishingTuning _t;
    private readonly IReadOnlyList<FishDef> _fish;
    private readonly Func<float> _hour;
    private readonly Func<Season>? _season;
    private readonly Random _rng;
    private readonly List<FishingCue> _cues = new();
    private bool _prevHeld;
    private float _chargeT;
    private float _wait;
    private float _nextNibble;
    private float _resultTime;

    public FishingPhase Phase { get; private set; } = FishingPhase.Ready;
    /// <summary>Seconds spent in the current phase.</summary>
    public float PhaseTime { get; private set; }
    /// <summary>Cast power 0..1 (live while charging, fixed after release).</summary>
    public float Power { get; private set; }
    /// <summary>How far the bobber lands, in tiles from the rod.</summary>
    public float CastDistance { get; private set; }
    /// <summary>Seconds since the last nibble (large when none).</summary>
    public float SinceNibble { get; private set; } = 99f;
    public FishDef? Fish { get; private set; }
    public CatchBar? Bar { get; private set; }
    public FishMotion? FishMotion { get; private set; }
    /// <summary>Catch progress 0..1 while reeling.</summary>
    public float Progress { get; private set; }
    public bool InBar { get; private set; }
    /// <summary>True while the fish has never left the bar this reel.</summary>
    public bool Perfect { get; private set; }
    public FishingOutcome Outcome { get; private set; }
    /// <summary>Length of the landed catch in centimetres.</summary>
    public int CatchCm { get; private set; }
    public IReadOnlyList<FishingCue> Cues => _cues;

    /// <summary>Line is in the water (bobber drawn at <see cref="CastDistance"/>).</summary>
    public bool LineOut => Phase is FishingPhase.Waiting or FishingPhase.Bite or FishingPhase.Reeling;

    public FishingSession(
        FishingTuning tuning,
        IReadOnlyList<FishDef> fish,
        Func<float> hour,
        Random rng,
        Func<Season>? season = null)
    {
        _t = tuning;
        _fish = fish;
        _hour = hour;
        _season = season;
        _rng = rng;
        // the press that opened the session must be released before it can cast
        _prevHeld = true;
    }

    /// <summary>Ready or showing a result: safe to walk away.</summary>
    public bool Idle => Phase is FishingPhase.Ready or FishingPhase.Result;

    public void Update(float dt, bool held)
    {
        _cues.Clear();
        var pressed = held && !_prevHeld;
        var released = !held && _prevHeld;
        _prevHeld = held;
        PhaseTime += dt;
        SinceNibble += dt;

        switch (Phase)
        {
            case FishingPhase.Ready:
                if (pressed)
                {
                    _chargeT = 0f;
                    Power = 0f;
                    Outcome = FishingOutcome.None;
                    Fish = null;
                    Bar = null;
                    FishMotion = null;
                    CatchCm = 0;
                    Enter(FishingPhase.Charging);
                }

                break;
            case FishingPhase.Charging:
                _chargeT += dt * _t.ChargeRate;
                var frac = _chargeT - MathF.Floor(_chargeT);
                Power = 1f - MathF.Abs(1f - frac * 2f);
                if (released || !held)
                {
                    CastDistance = _t.CastMin + (_t.CastMax - _t.CastMin) * Power;
                    _cues.Add(FishingCue.Cast);
                    Enter(FishingPhase.Casting);
                }

                break;
            case FishingPhase.Casting:
                if (PhaseTime >= _t.CastFlight)
                {
                    _cues.Add(FishingCue.Splash);
                    RollWait();
                    Enter(FishingPhase.Waiting);
                }

                break;
            case FishingPhase.Waiting:
                UpdateWaiting(pressed);
                break;
            case FishingPhase.Bite:
                if (pressed)
                    Hook();
                else if (PhaseTime >= _t.BiteWindow)
                    Finish(FishingOutcome.Missed, FishingCue.Missed);
                break;
            case FishingPhase.Reeling:
                UpdateReeling(dt, held);
                break;
            case FishingPhase.Result:
                if (PhaseTime >= _resultTime || (pressed && PhaseTime >= 0.35f))
                    Enter(FishingPhase.Ready);
                break;
        }
    }

    private void UpdateWaiting(bool pressed)
    {
        if (pressed)
        {
            Finish(FishingOutcome.ReeledIn, FishingCue.ReelIn);
            return;
        }

        if (PhaseTime >= _nextNibble && _wait - PhaseTime > 0.6f)
        {
            _cues.Add(FishingCue.Nibble);
            SinceNibble = 0f;
            _nextNibble = PhaseTime + 0.7f + (float)_rng.NextDouble() * 1.6f;
        }

        if (PhaseTime < _wait)
            return;
        Fish = FishPicker.Pick(_fish, _hour(), Power, _t.DepthBias, _rng, _season?.Invoke());
        if (Fish is null)
        {
            // nothing bites at this hour: keep floating
            RollWait();
            PhaseTime = 0f;
            return;
        }

        _cues.Add(FishingCue.Bite);
        Enter(FishingPhase.Bite);
    }

    private void Hook()
    {
        var fish = Fish!;
        if (fish.Junk)
        {
            RollSize(fish);
            Finish(FishingOutcome.Caught, FishingCue.Caught);
            return;
        }

        _cues.Add(FishingCue.Hook);
        Bar = new CatchBar(_t);
        FishMotion = new FishMotion(fish, _rng, _t.BarSize * 0.6f);
        Progress = _t.StartProgress;
        Perfect = true;
        InBar = true;
        Enter(FishingPhase.Reeling);
    }

    private void UpdateReeling(float dt, bool held)
    {
        Bar!.Update(dt, held);
        FishMotion!.Update(dt);
        InBar = Bar.Holds(FishMotion.Position);
        if (InBar)
        {
            Progress += _t.CatchRate * dt;
        }
        else
        {
            Perfect = false;
            Progress -= _t.DrainRate * dt;
        }

        if (Progress >= 1f)
        {
            Progress = 1f;
            RollSize(Fish!);
            Finish(FishingOutcome.Caught, FishingCue.Caught);
        }
        else if (Progress <= 0f)
        {
            Progress = 0f;
            Finish(FishingOutcome.Escaped, FishingCue.Escaped);
        }
    }

    private void RollSize(FishDef fish)
    {
        var r = (float)_rng.NextDouble();
        // perfect catches and long casts lean toward bigger fish
        var lean = (Perfect ? 0.25f : 0f) + Power * 0.15f;
        r = Math.Clamp(r + lean * (1f - r), 0f, 1f);
        CatchCm = fish.MinCm + (int)MathF.Round((fish.MaxCm - fish.MinCm) * r);
    }

    private void Finish(FishingOutcome outcome, FishingCue cue)
    {
        Outcome = outcome;
        _cues.Add(cue);
        _resultTime = outcome switch
        {
            FishingOutcome.Caught => _t.ResultTime,
            FishingOutcome.ReeledIn => 0.3f,
            _ => _t.ResultTime * 0.6f
        };
        Enter(FishingPhase.Result);
    }

    private void RollWait()
    {
        var baseWait = _t.BiteMin + (_t.BiteMax - _t.BiteMin) * (float)_rng.NextDouble();
        _wait = baseWait * (1f - _t.PowerWaitCut * Power);
        _nextNibble = 0.6f + (float)_rng.NextDouble() * 1.2f;
    }

    private void Enter(FishingPhase phase)
    {
        Phase = phase;
        PhaseTime = 0f;
    }
}
