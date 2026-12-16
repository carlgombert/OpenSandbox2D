namespace OpenSandbox2D.Fishing;

/// <summary>
/// A hooked fish inside the catch track (0 bottom, 1 top). It picks targets by behavior and springs toward
/// them; difficulty raises how often it picks and how stiff the spring is. Pure.
/// </summary>
public sealed class FishMotion
{
    private const float Lo = 0.04f;
    private const float Hi = 0.96f;

    private readonly FishDef _fish;
    private readonly Random _rng;
    private readonly float _d;
    private float _target;
    private float _rest;

    public float Position { get; private set; }
    public float Velocity { get; private set; }
    /// <summary>The last target; renderers can lean the fish toward it.</summary>
    public float Target => _target;

    public FishMotion(FishDef fish, Random rng, float start = 0.2f)
    {
        _fish = fish;
        _rng = rng;
        _d = Math.Clamp(fish.Difficulty / 100f, 0f, 1f);
        Position = _target = Math.Clamp(start, Lo, Hi);
        _rest = 0.4f;
    }

    public void Update(float dt)
    {
        if (dt <= 0f)
            return;
        _rest -= dt;
        if (_rest <= 0f)
            Retarget();

        var stiffness = Stiffness();
        var damping = 5.5f - 2.5f * _d;
        Velocity += (_target - Position) * stiffness * dt;
        Velocity *= MathF.Exp(-damping * dt);
        Position += Velocity * dt;
        if (Position < Lo)
        {
            Position = Lo;
            Velocity = MathF.Abs(Velocity) * 0.3f;
        }
        else if (Position > Hi)
        {
            Position = Hi;
            Velocity = -MathF.Abs(Velocity) * 0.3f;
        }
    }

    private float Stiffness() => _fish.Behavior switch
    {
        FishBehavior.Smooth => 10f + 14f * _d,
        FishBehavior.Dart => 7f + 16f * _d,
        _ => 16f + 30f * _d
    };

    private void Retarget()
    {
        var r = (float)_rng.NextDouble();
        var span = 0.25f + 0.65f * _d;
        _target = _fish.Behavior switch
        {
            FishBehavior.Smooth => Position + (r * 2f - 1f) * span * 0.6f,
            FishBehavior.Dart => Position + (Position < 0.5f ? 1f : -1f) * (0.2f + 0.2f * _d + r * 0.15f),
            FishBehavior.Sinker => Lo + r * r * span * 1.2f,
            FishBehavior.Floater => Hi - r * r * span * 1.2f,
            _ => Position + (r * 2f - 1f) * span
        };
        _target = Math.Clamp(_target, Lo, Hi);

        // calm spells shrink as difficulty rises; darters pause then burst
        var calm = 1.5f - 0.95f * _d;
        if (_fish.Behavior == FishBehavior.Dart)
            calm *= 1.6f;
        else if (_fish.Behavior == FishBehavior.Smooth)
            calm *= 1.3f;
        _rest = calm * (0.45f + (float)_rng.NextDouble() * 0.9f);
    }
}
