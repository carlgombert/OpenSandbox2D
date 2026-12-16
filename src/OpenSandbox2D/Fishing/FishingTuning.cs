namespace OpenSandbox2D.Fishing;

/// <summary>Feel of the cast, bite and reel. The catch track runs 0 (bottom) to 1 (top). Pure.</summary>
public sealed class FishingTuning
{
    /// <summary>Power meter sweeps 0→1→0 at this many full sweeps per second.</summary>
    public float ChargeRate { get; init; } = 0.9f;
    /// <summary>Cast reach in tiles at zero and full power.</summary>
    public float CastMin { get; init; } = 1.5f;
    public float CastMax { get; init; } = 5.5f;
    /// <summary>Seconds the bobber spends in the air.</summary>
    public float CastFlight { get; init; } = 0.55f;

    /// <summary>Seconds before a bite, rolled in this range; a full-power cast shortens it.</summary>
    public float BiteMin { get; init; } = 1.6f;
    public float BiteMax { get; init; } = 7.5f;
    /// <summary>Fraction of the wait removed by a perfect cast.</summary>
    public float PowerWaitCut { get; init; } = 0.4f;
    /// <summary>Seconds the player has to hook a biting fish.</summary>
    public float BiteWindow { get; init; } = 0.85f;
    /// <summary>Harder fish weigh this much more per unit of cast power (deeper water).</summary>
    public float DepthBias { get; init; } = 1.2f;

    /// <summary>Catch bar height as a fraction of the track.</summary>
    public float BarSize { get; init; } = 0.27f;
    /// <summary>Upward acceleration while holding, track/s².</summary>
    public float BarLift { get; init; } = 3.4f;
    /// <summary>Downward acceleration while released, track/s².</summary>
    public float BarGravity { get; init; } = 2.8f;
    /// <summary>Speed kept when the bar hits the bottom.</summary>
    public float BarBounce { get; init; } = 0.4f;

    /// <summary>Progress per second while the fish is in the bar.</summary>
    public float CatchRate { get; init; } = 0.3f;
    /// <summary>Progress lost per second while the fish is out of the bar.</summary>
    public float DrainRate { get; init; } = 0.2f;
    public float StartProgress { get; init; } = 0.3f;

    /// <summary>Seconds the catch is held up before fishing can resume.</summary>
    public float ResultTime { get; init; } = 1.6f;
}
