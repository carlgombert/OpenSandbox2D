namespace OpenSandbox2D.Minigames;

/// <summary>What happened to one rep.</summary>
public enum RepResult
{
    None,
    /// <summary>Pressed while the bar was in the depth window: the rep counts.</summary>
    Good,
    /// <summary>Pressed above the depth window: a quarter squat, no rep.</summary>
    Shallow,
    /// <summary>Never pressed: the bar came back up on its own, no rep.</summary>
    Missed
}

/// <summary>
/// Leg day at the squat rack (pure rules, no MonoGame). Each rep the bar sinks and rises on its own over one
/// cycle; <see cref="Depth01"/> goes 0 (standing) to 1 (bottom) and back. Press once per rep while the depth is
/// inside the window at the bottom to drive it up. A shallow press or no press is a strike. Every good rep
/// shortens the cycle and narrows the window (the legs are going). Win at <see cref="Target"/> good reps; lose at
/// <see cref="MaxStrikes"/> strikes. A short rest at the top between reps ignores presses.
/// </summary>
public sealed class SquatSet
{
    private readonly float _baseCycle;
    private readonly float _fatigue;
    private readonly float _zone;
    private readonly float _zoneShrink;
    private readonly float _minZone;
    private readonly float _rest;
    private float _phase;
    private float _restTimer;

    public SquatSet(int reps = 8, int strikes = 3, float cycleSeconds = 1.9f, float fatigue = 0.06f,
        float zone = 0.2f, float zoneShrink = 0.012f, float minZone = 0.09f, float restSeconds = 0.45f)
    {
        Target = Math.Max(1, reps);
        MaxStrikes = Math.Max(1, strikes);
        _baseCycle = Math.Max(0.4f, cycleSeconds);
        _fatigue = Math.Max(0f, fatigue);
        _zone = Math.Clamp(zone, 0.02f, 0.9f);
        _zoneShrink = Math.Max(0f, zoneShrink);
        _minZone = Math.Clamp(minZone, 0.02f, _zone);
        _rest = Math.Max(0f, restSeconds);
        _restTimer = _rest;
    }

    public int Target { get; }
    public int MaxStrikes { get; }
    public int Reps { get; private set; }
    public int Strikes { get; private set; }
    public bool Won => Reps >= Target;
    public bool Failed => !Won && Strikes >= MaxStrikes;
    public bool Done => Won || Failed;

    /// <summary>Resting at the top between reps (presses are ignored).</summary>
    public bool Resting => !Done && _restTimer > 0f;

    /// <summary>True once the player has pressed during the current rep.</summary>
    public bool PressedThisRep { get; private set; }

    /// <summary>0 standing, 1 at the bottom of the squat.</summary>
    public float Depth01 => Resting || Done ? 0f : MathF.Sin(MathF.PI * Math.Clamp(_phase, 0f, 1f));

    /// <summary>Seconds for one full rep (down and up) right now.</summary>
    public float CycleSeconds => _baseCycle / (1f + _fatigue * Reps);

    /// <summary>Size of the depth window at the bottom, as a share of full depth.</summary>
    public float Window01 => Math.Max(_minZone, _zone - _zoneShrink * Reps);

    /// <summary>Depth the bar must reach for a press to count.</summary>
    public float DepthNeeded => 1f - Window01;

    public bool InWindow => !Resting && !Done && Depth01 >= DepthNeeded;

    /// <summary>The last rep's result (for the spotter's bark), until the next rep resolves.</summary>
    public RepResult Last { get; private set; }

    /// <summary>0..100 share of the set completed.</summary>
    public int Score => Reps * 100 / Target;

    /// <summary>Advance the bar. Returns <see cref="RepResult.Missed"/> on the frame a rep runs out unpressed.</summary>
    public RepResult Update(float dt)
    {
        if (Done || dt <= 0f)
            return RepResult.None;
        if (_restTimer > 0f)
        {
            _restTimer -= dt;
            if (_restTimer > 0f)
                return RepResult.None;
            dt = -_restTimer;
            _restTimer = 0f;
            _phase = 0f;
            PressedThisRep = false;
        }

        _phase += dt / CycleSeconds;
        if (_phase < 1f)
            return RepResult.None;
        if (PressedThisRep)
        {
            EndRep();
            return RepResult.None;
        }

        Strikes++;
        Last = RepResult.Missed;
        EndRep();
        return RepResult.Missed;
    }

    /// <summary>Drive up. Counts once per rep; ignored while resting or when the set is over.</summary>
    public RepResult Press()
    {
        if (Done || Resting || PressedThisRep)
            return RepResult.None;
        PressedThisRep = true;
        if (InWindow)
        {
            Reps++;
            Last = RepResult.Good;
            EndRep();
            return RepResult.Good;
        }

        Strikes++;
        Last = RepResult.Shallow;
        return RepResult.Shallow;
    }

    private void EndRep()
    {
        _phase = 0f;
        _restTimer = Done ? 0f : _rest;
        PressedThisRep = false;
    }
}
