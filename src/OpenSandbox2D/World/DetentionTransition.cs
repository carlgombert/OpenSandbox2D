namespace OpenSandbox2D.World;

/// <summary>
/// Pure-C# detention/booking fade transition (mirrors <see cref="SleepTransition"/>):
/// fades to dark, holds briefly with booking text, fires the release callback once, then fades back in.
/// </summary>
public sealed class DetentionTransition
{
    public const float FadeOutSeconds = 0.55f;
    public const float HoldSeconds = 1.65f;
    public const float FadeInSeconds = 0.65f;

    private enum Phase
    {
        Idle,
        FadeOut,
        Hold,
        FadeIn
    }

    private Phase _phase = Phase.Idle;
    private float _elapsed;

    public bool Active => _phase != Phase.Idle;
    public string HeadlineEn { get; private set; } = "DETAINED";
    public string DetailEn { get; private set; } = "";
    public bool ShowCaption => _phase == Phase.Hold || (_phase == Phase.FadeOut && Alpha > 0.7f);

    /// <summary>Screen blackout opacity 0..1.</summary>
    public float Alpha => _phase switch
    {
        Phase.FadeOut => Math.Clamp(_elapsed / FadeOutSeconds, 0f, 1f),
        Phase.Hold => 1f,
        Phase.FadeIn => 1f - Math.Clamp(_elapsed / FadeInSeconds, 0f, 1f),
        _ => 0f
    };

    public bool TryStart(string headlineEn, string detailEn)
    {
        if (Active)
            return false;
        HeadlineEn = headlineEn;
        DetailEn = detailEn;
        _phase = Phase.FadeOut;
        _elapsed = 0f;
        return true;
    }

    /// <summary>Advances the detention fade. Returns true once at the midpoint when the player should be released.</summary>
    public bool Update(float dt)
    {
        if (!Active)
            return false;

        _elapsed += MathF.Max(0f, dt);
        switch (_phase)
        {
            case Phase.FadeOut when _elapsed >= FadeOutSeconds:
                _phase = Phase.Hold;
                _elapsed = 0f;
                return false;
            case Phase.Hold when _elapsed >= HoldSeconds:
                _phase = Phase.FadeIn;
                _elapsed = 0f;
                return true;
            case Phase.FadeIn when _elapsed >= FadeInSeconds:
                _phase = Phase.Idle;
                _elapsed = 0f;
                return false;
            default:
                return false;
        }
    }

    public void Reset()
    {
        _phase = Phase.Idle;
        _elapsed = 0f;
    }
}
