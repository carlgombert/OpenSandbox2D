namespace OpenSandbox2D.Minigames;

public enum DartsTurn
{
    Player,
    Peter,
    Done
}

/// <summary>
/// Bar darts against Peter (pure rules, no MonoGame). Three rounds of three darts, highest total wins (a tie is
/// Peter's). On your turn the crosshair drifts over the board in a slow loop that widens every round. Hold the
/// button and the hand steadies (the drift all but stops) for about a second; hold longer and it starts to shake,
/// worse than before. Let go to throw: the dart lands where the crosshair is, give or take. Peter throws between
/// your rounds from a script: two decent rounds, then one in the wall.
/// </summary>
public sealed class DartsMatch
{
    public const int Rounds = 3;
    public const int DartsPerRound = 3;

    /// <summary>Peter's darts, by round: (wedge, radius, nudge degrees). A radius past the surround is the wall.</summary>
    public static readonly (int Number, float Radius, float Nudge)[][] PeterScript =
    {
        new[] { (20, 0.42f, -3f), (5, 0.78f, 4f), (20, 0.71f, 5f) },          // 20, 5, 20
        new[] { (20, 0.36f, 2f), (1, 0.81f, -4f), (18, 0.70f, 3f) },         // 20, 1, 18
        new[] { (12, 0.47f, 3f), (11, 1.46f, 0f), (14, 0.30f, -5f) },        // 12, wall, 14
    };

    private const float PeterDartEvery = 0.75f;
    private const float TurnPause = 1.1f;

    private readonly Random _rng;
    private readonly float _drift;
    private readonly float _driftGrow;
    private readonly float _steadySeconds;
    private readonly List<DartHit> _onBoard = new();
    private readonly int[] _playerRounds = new int[Rounds];
    private readonly int[] _peterRounds = new int[Rounds];
    private float _phase;
    private float _hold = -1f;          // seconds held on this aim, -1 when not holding
    private bool _needRelease;          // a press that began off-turn must be let go first
    private float _turnTimer;
    private float _tremorTimer;
    private (float X, float Y) _tremor;
    private (float X, float Y) _tremorFrom;
    private (float X, float Y) _tremorTo;
    private readonly float _p1;
    private readonly float _p2;

    /// <param name="drift">Radius of the crosshair's loop in round one, in board units.</param>
    /// <param name="driftGrow">How much wider the loop gets each round.</param>
    /// <param name="steadySeconds">How long a held breath keeps the hand still before it starts to shake.</param>
    public DartsMatch(int seed, float drift = 0.42f, float driftGrow = 0.12f, float steadySeconds = 1f)
    {
        _rng = new Random(seed);
        _drift = Math.Clamp(drift, 0.05f, 1.2f);
        _driftGrow = Math.Max(0f, driftGrow);
        _steadySeconds = Math.Max(0.2f, steadySeconds);
        _p1 = (float)(_rng.NextDouble() * MathF.Tau);
        _p2 = (float)(_rng.NextDouble() * MathF.Tau);
        Aim = Loop();
    }

    public DartsTurn Turn { get; private set; } = DartsTurn.Player;
    public int Round { get; private set; }
    /// <summary>Darts thrown so far this turn (yours or Peter's).</summary>
    public int Thrown { get; private set; }
    public int PlayerTotal { get; private set; }
    public int PeterTotal { get; private set; }
    public IReadOnlyList<int> PlayerRounds => _playerRounds;
    public IReadOnlyList<int> PeterRounds => _peterRounds;
    public bool Done => Turn == DartsTurn.Done;
    public bool Won => Done && PlayerTotal > PeterTotal;

    /// <summary>The darts in the board now: this turn's, cleared when the next turn starts.</summary>
    public IReadOnlyList<DartHit> OnBoard => _onBoard;

    /// <summary>The crosshair in board units.</summary>
    public (float X, float Y) Aim { get; private set; }

    /// <summary>The last dart thrown (either player) and who threw it, until the next.</summary>
    public DartHit? Last { get; private set; }
    public bool LastWasPeter { get; private set; }

    /// <summary>0 relaxed, 1 at its steadiest.</summary>
    public float Steadiness => _hold < 0f ? 0f : Math.Clamp(_hold / 0.3f, 0f, 1f) * (Shaking ? 0f : 1f);

    /// <summary>Held too long: the hand is shaking.</summary>
    public bool Shaking => _hold > _steadySeconds;

    /// <summary>Between turns, nobody throws (darts are being pulled out of the cork).</summary>
    public bool Pausing => _turnTimer > 0f && Turn == DartsTurn.Player;

    /// <summary>Radius of the drift loop this round.</summary>
    public float Drift => _drift + _driftGrow * Round;

    public int Score => Won ? 100 : 0;

    /// <summary>One frame. <paramref name="held"/>: the throw button is down. Returns a dart that landed, if any.</summary>
    public DartHit? Update(bool held, float dt)
    {
        if (Done)
            return null;
        Last = null;
        if (Turn == DartsTurn.Peter)
        {
            _needRelease |= held;
            return StepPeter(dt);
        }

        if (_turnTimer > 0f)
        {
            _turnTimer -= dt;
            _needRelease |= held;
            AdvanceDrift(dt, 1f);
            return null;
        }

        if (_needRelease)
        {
            _needRelease = held;
            AdvanceDrift(dt, 1f);
            return null;
        }

        if (held)
        {
            _hold = _hold < 0f ? 0f : _hold + dt;
            // steadying: the loop all but stops; past the breath it runs faster than ever and the hand shakes
            var speed = Shaking ? 1.25f + (_hold - _steadySeconds) * 0.9f : 1f - 0.88f * Math.Clamp(_hold / 0.3f, 0f, 1f);
            AdvanceDrift(dt, speed);
            return null;
        }

        if (_hold >= 0f)
        {
            _hold = -1f;
            return Throw();
        }

        AdvanceDrift(dt, 1f);
        return null;
    }

    private void AdvanceDrift(float dt, float speed)
    {
        // a slow, lopsided figure-of-eight, faster in later rounds
        _phase += dt * speed * (0.85f + 0.12f * Round);
        var shake = Shaking ? Math.Min(0.35f, 0.05f + (_hold - _steadySeconds) * 0.22f) : 0f;
        _tremorTimer -= dt;
        if (_tremorTimer <= 0f)
        {
            _tremorTimer = 0.06f;
            _tremorFrom = _tremorTo;
            _tremorTo = ((float)(_rng.NextDouble() * 2 - 1) * shake, (float)(_rng.NextDouble() * 2 - 1) * shake);
        }

        var k = 1f - Math.Clamp(_tremorTimer / 0.06f, 0f, 1f);
        _tremor = (_tremorFrom.X + (_tremorTo.X - _tremorFrom.X) * k, _tremorFrom.Y + (_tremorTo.Y - _tremorFrom.Y) * k);
        var (lx, ly) = Loop();
        Aim = (lx + _tremor.X, ly + _tremor.Y);
    }

    /// <summary>The loop is centred a little above the bull, so the treble twenty is just in reach at its top.</summary>
    private (float X, float Y) Loop() =>
        (Drift * MathF.Sin(_phase * 1.3f + _p1), -0.2f + Drift * 0.9f * MathF.Sin(_phase * 1.9f + _p2));

    private DartHit Throw()
    {
        // the release costs a little accuracy: more when shaking
        var spread = Shaking ? 0.07f : 0.025f;
        var hit = DartBoard.Score(Aim.X + Gauss() * spread, Aim.Y + Gauss() * spread);
        Land(hit, peter: false);
        _playerRounds[Round] += hit.Points;
        PlayerTotal += hit.Points;
        if (Thrown >= DartsPerRound)
        {
            Turn = DartsTurn.Peter;
            Thrown = 0;
            _turnTimer = TurnPause;
        }

        return hit;
    }

    private DartHit? StepPeter(float dt)
    {
        _turnTimer -= dt;
        if (_turnTimer > 0f)
            return null;
        if (Thrown >= DartsPerRound)
        {
            // Peter pulls his darts: your next round, or the end
            Thrown = 0;
            _onBoard.Clear();
            Round++;
            Turn = Round >= Rounds ? DartsTurn.Done : DartsTurn.Player;
            _turnTimer = Turn == DartsTurn.Player ? 0.35f : 0f;
            return null;
        }

        if (Thrown == 0)
            _onBoard.Clear();   // he pulls yours first
        var (n, r, nudge) = PeterScript[Round][Thrown];
        var (x, y) = DartBoard.PointIn(n, r, nudge);
        var hit = DartBoard.Score(x, y);
        Land(hit, peter: true);
        _peterRounds[Round] += hit.Points;
        PeterTotal += hit.Points;
        _turnTimer = Thrown >= DartsPerRound ? TurnPause : PeterDartEvery;
        return hit;
    }

    private void Land(DartHit hit, bool peter)
    {
        _onBoard.Add(hit);
        Thrown++;
        Last = hit;
        LastWasPeter = peter;
    }

    private float Gauss()
    {
        var u1 = 1.0 - _rng.NextDouble();
        var u2 = _rng.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
    }

    /// <summary>Peter's total if he throws his script: what you have to beat.</summary>
    public static int PeterScriptTotal() =>
        PeterScript.Sum(round => round.Sum(d =>
        {
            var (x, y) = DartBoard.PointIn(d.Number, d.Radius, d.Nudge);
            return DartBoard.Score(x, y).Points;
        }));
}
