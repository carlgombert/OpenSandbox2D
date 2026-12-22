namespace OpenSandbox2D.Throwing;

/// <summary>World constants for carrying and throwing (the "tuning" block of throwables.json). Pixels and seconds.</summary>
public sealed record ThrowTuning
{
    /// <summary>Downward acceleration of anything in the air, px/s².</summary>
    public float Gravity { get; init; } = 520f;
    /// <summary>How far from the body centre a thing can be lifted, px.</summary>
    public float Reach { get; init; } = 20f;
    /// <summary>Height a thing is held at, and leaves the hands from, px above the feet.</summary>
    public float HoldHeight { get; init; } = 22f;
    /// <summary>Longest throw of something weightless, px.</summary>
    public float MaxRange { get; init; } = 150f;
    /// <summary>Shortest maximum range, however heavy, px.</summary>
    public float MinRange { get; init; } = 28f;
    /// <summary>Weight (kg) at which the maximum range halves.</summary>
    public float RangeFalloff { get; init; } = 14f;
    /// <summary>Ground speed of a throw of something weightless, px/s.</summary>
    public float ThrowSpeed { get; init; } = 240f;
    /// <summary>Weight (kg) at which throw speed halves.</summary>
    public float SpeedFalloff { get; init; } = 30f;
    /// <summary>Slowest throw, px/s.</summary>
    public float MinSpeed { get; init; } = 70f;
    /// <summary>Shortest time in the air, s (a throw at your own feet still arcs).</summary>
    public float MinFlight { get; init; } = 0.2f;
    /// <summary>A person is struck by anything this low over their feet, px.</summary>
    public float TargetHeight { get; init; } = 26f;
    /// <summary>Impact speed that deals the listed damage, px/s.</summary>
    public float DamageRefSpeed { get; init; } = 200f;
    /// <summary>Ground soaks up part of a landing: landing speed counts this much toward breaking.</summary>
    public float GroundImpactScale { get; init; } = 0.7f;
    /// <summary>Vertical speed under which a landing stops bouncing, px/s.</summary>
    public float BounceMinSpeed { get; init; } = 55f;
    /// <summary>Ground friction while sliding, 1/s.</summary>
    public float Friction { get; init; } = 7f;
    /// <summary>A slide this slow comes to rest, px/s.</summary>
    public float SettleSpeed { get; init; } = 6f;
    /// <summary>Speed kept by a thing that strikes a person, fraction.</summary>
    public float HitDamping { get; init; } = 0.25f;
}
