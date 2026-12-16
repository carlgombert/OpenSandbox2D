namespace OpenSandbox2D.Audio;

/// <summary>
/// Tracks walk-cycle frames and resolves surface-appropriate footsteps. Pure C#, no MonoGame types.
/// </summary>
public sealed class FootstepTracker
{
    private const float StridePitchDelta = 0.045f;
    private int _lastFrame;

    /// <summary>
    /// Call once per frame after player movement. Returns a footstep to play on foot-plant frames (1 and 3),
    /// or null on idle/passing frames.
    /// </summary>
    public (string SfxId, float Volume, float Pitch)? Update(bool isMoving, int animFrame, string? tileKey, bool onRug = false)
    {
        if (!isMoving)
        {
            _lastFrame = 0;
            return null;
        }

        if (animFrame == _lastFrame)
            return null;

        _lastFrame = animFrame;
        if (animFrame is not (1 or 3))
            return null;

        var id = SurfaceFor(tileKey, onRug);
        var pitch = animFrame == 1 ? -StridePitchDelta : StridePitchDelta;
        return (id, 1f, pitch);
    }

    public void Reset() => _lastFrame = 0;

    /// <summary>Maps a tile kind key (and optional rug override) to its footstep recipe id.</summary>
    public static string SurfaceFor(string? tileKey, bool onRug = false)
    {
        if (onRug)
            return WorldSfx.StepCarpet;

        return tileKey?.ToLowerInvariant() switch
        {
            "carpet" or "carpet_sea" => WorldSfx.StepCarpet,
            "woodfloor" or "parquet" or "dock" => WorldSfx.StepWood,
            "grass" or "tallgrass" or "flowers" or "bush" => WorldSfx.StepGrass,
            "gravel" or "path" or "dirt" or "sand" or "rail" or "rubble" => WorldSfx.StepGravel,
            "mud" => WorldSfx.StepMud,
            _ => WorldSfx.StepStone
        };
    }
}
