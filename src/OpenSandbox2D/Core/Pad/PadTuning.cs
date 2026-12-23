namespace OpenSandbox2D.Core.Pad;

/// <summary>Deadzones, sensitivity, aim assist and rumble. Loaded from content/data/gamepad.json.</summary>
public sealed class PadTuning
{
    /// <summary>Left stick, walking: radial deadzone.</summary>
    public float MoveDeadzone { get; set; } = 0.24f;
    /// <summary>Right stick, aiming: radial deadzone.</summary>
    public float AimDeadzone { get; set; } = 0.18f;
    /// <summary>Menu cursor stick: radial deadzone.</summary>
    public float CursorDeadzone { get; set; } = 0.16f;
    /// <summary>Stick travel that already counts as full deflection.</summary>
    public float OuterDeadzone { get; set; } = 0.94f;
    /// <summary>Output just past the deadzone, so the first nudge already moves the aim or cursor.</summary>
    public float AntiDeadzone { get; set; } = 0.08f;
    /// <summary>Response exponent for aim distance (1 linear, 2 finer near centre).</summary>
    public float AimCurve { get; set; } = 1.4f;
    /// <summary>Response exponent for the menu cursor.</summary>
    public float CursorCurve { get; set; } = 2.2f;

    /// <summary>Menu cursor top speed in virtual pixels per second (480×270 screen).</summary>
    public float CursorSpeed { get; set; } = 230f;
    /// <summary>Extra speed after holding the stick fully over for a moment (1 = none).</summary>
    public float CursorBoost { get; set; } = 1.7f;

    /// <summary>Crosshair distance from the shoulder at the lightest aim, in pixels.</summary>
    public float AimRadiusMin { get; set; } = 22f;
    /// <summary>Crosshair distance at full deflection, in pixels.</summary>
    public float AimRadiusMax { get; set; } = 104f;
    /// <summary>Scales aim distance; 1 is default.</summary>
    public float AimSensitivity { get; set; } = 1f;
    /// <summary>How fast the crosshair follows the stick (per second; higher is snappier).</summary>
    public float AimSmoothing { get; set; } = 28f;
    /// <summary>With the right stick idle, the crosshair swings round to the walking direction.</summary>
    public bool AimFollowsMove { get; set; } = true;
    public float AimFollowDelay { get; set; } = 0.35f;

    public bool AimAssist { get; set; } = true;
    /// <summary>Half-angle of the cone in which a hostile can pull the aim.</summary>
    public float AimAssistConeDegrees { get; set; } = 9f;
    /// <summary>Most the aim is ever bent toward a target.</summary>
    public float AimAssistMaxBendDegrees { get; set; } = 4f;
    /// <summary>Fraction of the angle to the target that is corrected (capped by max bend).</summary>
    public float AimAssistStrength { get; set; } = 0.5f;
    public float AimAssistRange { get; set; } = 170f;

    public float TriggerPress { get; set; } = 0.35f;
    public float TriggerRelease { get; set; } = 0.2f;

    public float NavRepeatDelay { get; set; } = 0.38f;
    public float NavRepeatRate { get; set; } = 0.09f;

    /// <summary>Stick travel that marks the pad as the device in use (prompt and cursor switching).</summary>
    public float ActivityThreshold { get; set; } = 0.45f;

    public bool Rumble { get; set; } = true;
    public float RumbleStrength { get; set; } = 1f;

    /// <summary>Pause the game when the controller in use is unplugged (solo only).</summary>
    public bool PauseOnDisconnect { get; set; } = true;
}
