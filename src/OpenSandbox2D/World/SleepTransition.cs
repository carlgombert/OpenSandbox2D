namespace OpenSandbox2D.World;

public enum SleepPhase
{
    Idle,
    FadingOut,
    Asleep,
    FadingIn
}

/// <summary>
/// Fade-to-black timeline for sleeping in a bed. Pure C#: the scene reads <see cref="Alpha"/>
/// and acts once when <see cref="Update"/> reports the screen has gone fully dark.
/// </summary>
public sealed class SleepTransition
{
    /// <summary>Everyone wakes at seven, whenever they lay down.</summary>
    public const float WakeHour = 7f;

    public const float FadeOutSeconds = 0.8f;
    public const float AsleepSeconds = 0.7f;
    public const float FadeInSeconds = 1.1f;

    private float _t;

    public SleepPhase Phase { get; private set; } = SleepPhase.Idle;
    public bool Active => Phase != SleepPhase.Idle;

    /// <summary>Black overlay opacity in [0, 1].</summary>
    public float Alpha => Phase switch
    {
        SleepPhase.FadingOut => Math.Clamp(_t / FadeOutSeconds, 0f, 1f),
        SleepPhase.Asleep => 1f,
        SleepPhase.FadingIn => 1f - Math.Clamp(_t / FadeInSeconds, 0f, 1f),
        _ => 0f
    };

    public bool TryStart()
    {
        if (Active)
            return false;
        Phase = SleepPhase.FadingOut;
        _t = 0f;
        return true;
    }

    /// <summary>Advance the fade. Returns true on the single frame the screen goes fully black.</summary>
    public bool Update(float dt)
    {
        if (!Active)
            return false;

        _t += Math.Max(0f, dt);
        switch (Phase)
        {
            case SleepPhase.FadingOut when _t >= FadeOutSeconds:
                Phase = SleepPhase.Asleep;
                _t = 0f;
                return true;
            case SleepPhase.Asleep when _t >= AsleepSeconds:
                Phase = SleepPhase.FadingIn;
                _t = 0f;
                break;
            case SleepPhase.FadingIn when _t >= FadeInSeconds:
                Phase = SleepPhase.Idle;
                _t = 0f;
                break;
        }

        return false;
    }

    /// <summary>Hours of sleep from <paramref name="hour"/> to the next <paramref name="wakeHour"/> (never zero).</summary>
    public static float HoursUntilWake(float hour, float wakeHour = WakeHour)
    {
        var h = hour % 24f;
        if (h < 0f)
            h += 24f;
        var span = wakeHour - h;
        if (span <= 0f)
            span += 24f;
        return span;
    }
}
