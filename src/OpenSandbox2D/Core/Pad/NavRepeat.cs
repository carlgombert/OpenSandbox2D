namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Turns a held direction (-1, 0, 1) into edge pulses with key-repeat: one step at once, then after
/// <c>delay</c> one step every <c>rate</c> seconds while it stays held.
/// </summary>
public sealed class NavRepeat
{
    private int _dir;
    private float _timer;

    public int Step(int dir, float dt, float delay, float rate)
    {
        dir = Math.Sign(dir);
        if (dir == 0)
        {
            _dir = 0;
            _timer = 0f;
            return 0;
        }

        if (dir != _dir)
        {
            _dir = dir;
            _timer = delay;
            return dir;
        }

        _timer -= dt;
        if (_timer > 0f)
            return 0;
        _timer += MathF.Max(0.01f, rate);
        return dir;
    }

    public void Reset()
    {
        _dir = 0;
        _timer = 0f;
    }
}
