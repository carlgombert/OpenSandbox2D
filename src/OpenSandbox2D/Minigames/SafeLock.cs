namespace OpenSandbox2D.Minigames;

/// <summary>What happened when the player pressed "set" on the dial.</summary>
public enum SafeSetResult
{
    /// <summary>The dial is jammed or the safe is already open.</summary>
    Ignored,
    /// <summary>The wheel caught: one number of the combination is in.</summary>
    WheelSet,
    /// <summary>The last wheel caught: the door is open.</summary>
    Opened,
    /// <summary>Wrong number: the dial jams for a moment and the attempt counts against you.</summary>
    Jammed
}

/// <summary>
/// A combination safe, played by feel: turn the dial, listen to the wheel pack, and set each number when it
/// clicks loudest. Pure rules (no MonoGame): the screen turns, reads <see cref="Signal"/> and calls
/// <see cref="TrySet"/>.
/// <para>
/// The dial reads 0..<see cref="DialSize"/>-1. For the wheel being worked, <see cref="Signal"/> rises from 0 at
/// <see cref="Window"/> numbers away to 1 on the number itself. Passing over the right number the dial catches
/// (a small detent) so a careful hand can stop on it. Setting on a wrong number jams the dial for
/// <see cref="JamSeconds"/>.
/// </para>
/// </summary>
public sealed class SafeLock
{
    public const float DetentWidth = 0.55f;

    private readonly int[] _combination;
    private readonly bool[] _set;
    private float _value;
    private float _detentLeft;

    public int DialSize { get; }
    public float Window { get; }
    public float JamSeconds { get; }
    public IReadOnlyList<int> Combination => _combination;
    public int WheelCount => _combination.Length;
    public int CurrentWheel { get; private set; }
    public float JamTimer { get; private set; }
    public int Jams { get; private set; }
    public bool IsOpen => CurrentWheel >= _combination.Length;
    public bool IsJammed => JamTimer > 0f;

    /// <summary>The dial position, 0..DialSize (continuous).</summary>
    public float Value => _value;

    /// <summary>The number under the index mark.</summary>
    public int Reading => ((int)MathF.Round(_value) % DialSize + DialSize) % DialSize;

    public SafeLock(IReadOnlyList<int> combination, float window = 10f, int dialSize = 100, float jamSeconds = 1.4f, float start = 0f)
    {
        if (combination is null || combination.Count == 0)
            throw new ArgumentException("A safe needs at least one number.", nameof(combination));
        if (dialSize < 10)
            throw new ArgumentOutOfRangeException(nameof(dialSize));
        DialSize = dialSize;
        _combination = combination.Select(n => (n % dialSize + dialSize) % dialSize).ToArray();
        _set = new bool[_combination.Length];
        Window = MathF.Max(1f, window);
        JamSeconds = MathF.Max(0f, jamSeconds);
        _value = Wrap(start);
    }

    public bool IsWheelSet(int wheel) => wheel >= 0 && wheel < _set.Length && _set[wheel];

    /// <summary>Marks the first wheels as already set (an inside man wrote the number down).</summary>
    public void Preset(int wheels)
    {
        for (var i = 0; i < Math.Min(wheels, _set.Length); i++)
            _set[i] = true;
        CurrentWheel = Math.Max(CurrentWheel, Math.Min(wheels, _set.Length));
    }

    /// <summary>Distance on the dial (wrapping) from the reading to the current wheel's number.</summary>
    public float DistanceToTarget
    {
        get
        {
            if (IsOpen)
                return 0f;
            var d = MathF.Abs(_value - _combination[CurrentWheel]) % DialSize;
            return MathF.Min(d, DialSize - d);
        }
    }

    /// <summary>0..1: how loud the wheel pack is. 1 on the number.</summary>
    public float Signal => IsOpen ? 0f : Math.Clamp(1f - DistanceToTarget / Window, 0f, 1f);

    /// <summary>True when the reading is exactly the current wheel's number.</summary>
    public bool OnTarget => !IsOpen && Reading == _combination[CurrentWheel];

    public void Update(float dt)
    {
        if (JamTimer > 0f)
            JamTimer = MathF.Max(0f, JamTimer - dt);
    }

    /// <summary>
    /// Turns the dial by <paramref name="numbers"/> (positive = clockwise). Returns the numbers crossed, for ticks.
    /// Jammed dials do not turn. Crossing the right number spends motion on the detent first.
    /// </summary>
    public int Turn(float numbers)
    {
        if (IsJammed || IsOpen || numbers == 0f)
            return 0;

        var target = _combination[CurrentWheel];
        var before = _value;
        var remaining = numbers;

        // Leaving the right number costs a little extra motion: the wheel has caught.
        if (Reading == target && _detentLeft > 0f)
        {
            var spend = MathF.Min(MathF.Abs(remaining), _detentLeft);
            _detentLeft -= spend;
            remaining -= MathF.Sign(remaining) * spend;
            if (MathF.Abs(remaining) <= 0f)
                return 0;
        }

        var next = before + remaining;
        // Passing over the target: stop on it and arm the detent.
        if (Crosses(before, next, target))
        {
            _value = Wrap(target);
            _detentLeft = DetentWidth;
        }
        else
        {
            _value = Wrap(next);
            if (Reading != target)
                _detentLeft = DetentWidth;
        }

        return Math.Abs((int)MathF.Floor(before + remaining) - (int)MathF.Floor(before));
    }

    public SafeSetResult TrySet()
    {
        if (IsOpen || IsJammed)
            return SafeSetResult.Ignored;
        if (!OnTarget)
        {
            Jams++;
            JamTimer = JamSeconds;
            return SafeSetResult.Jammed;
        }

        _set[CurrentWheel] = true;
        CurrentWheel++;
        _detentLeft = 0f;
        return IsOpen ? SafeSetResult.Opened : SafeSetResult.WheelSet;
    }

    private bool Crosses(float from, float to, int target)
    {
        if (MathF.Abs(to - from) < 0.0001f)
            return false;
        var lo = MathF.Min(from, to);
        var hi = MathF.Max(from, to);
        // the target and its wrapped copies; the start point itself does not count
        for (var k = (int)MathF.Floor(lo / DialSize) - 1; k <= (int)MathF.Ceiling(hi / DialSize) + 1; k++)
        {
            var t = target + k * DialSize;
            var startsOn = MathF.Abs(t - from) < 0.5f;
            if (!startsOn && t >= lo - 0.0001f && t <= hi + 0.0001f)
                return true;
        }

        return false;
    }

    private float Wrap(float v) => ((v % DialSize) + DialSize) % DialSize;
}
