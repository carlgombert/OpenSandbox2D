namespace OpenSandbox2D.World.Stacks;

public enum StacksOperatorEvent { None, Warn, Go }

/// <summary>
/// The grad student at the master panel: every so often picks an aisle (never the one already open), sounds the
/// buzzer for <see cref="StacksOperatorDef.Warn"/> seconds, then rolls the bank. Whatever aisle was open closes.
/// </summary>
public sealed class StacksOperator
{
    private readonly StacksOperatorDef _def;
    private readonly Random _rng;
    private float _timer;
    private float _warn;

    public StacksOperator(StacksOperatorDef def, int seed)
    {
        _def = def;
        _rng = new Random(seed);
        _timer = NextWait();
    }

    /// <summary>The aisle about to be opened while the buzzer sounds, else null.</summary>
    public int? Pending { get; private set; }

    /// <summary>Seconds of buzzer left (0 when nothing is pending).</summary>
    public float WarnLeft => Pending is null ? 0f : _warn;

    private float NextWait() => _def.EveryMin + (float)_rng.NextDouble() * MathF.Max(0f, _def.EveryMax - _def.EveryMin);

    public StacksOperatorEvent Update(float dt, ShelfBank bank, bool working)
    {
        if (!working)
        {
            Pending = null;
            _timer = MathF.Max(_timer, _def.EveryMin * 0.5f);
            return StacksOperatorEvent.None;
        }

        if (Pending is { } slot)
        {
            _warn -= dt;
            if (_warn > 0f)
                return StacksOperatorEvent.None;
            Pending = null;
            _timer = NextWait();
            bank.Request(slot);
            return StacksOperatorEvent.Go;
        }

        if (bank.Moving)
            return StacksOperatorEvent.None;
        _timer -= dt;
        if (_timer > 0f)
            return StacksOperatorEvent.None;
        var pick = _rng.Next(bank.Def.Slots - 1);
        Pending = pick >= bank.Gap ? pick + 1 : pick;
        _warn = _def.Warn;
        return StacksOperatorEvent.Warn;
    }
}
