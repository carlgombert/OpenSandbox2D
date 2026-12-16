namespace OpenSandbox2D.Rendering;

/// <summary>
/// Integer pixel snap for draw transforms. Simulation stays float.
/// Camera uses floor so a stable view pixel does not jitter under subpixel motion.
/// Actors/props use round at draw time only.
/// </summary>
public static class PixelSnap
{
    public static float SnapCamera(float value) => MathF.Floor(value);

    public static int SnapWorld(float world) => (int)MathF.Round(world);

    /// <summary>World pixel → screen pixel given a (possibly fractional) camera.</summary>
    public static int ToScreen(float world, float camera) =>
        SnapWorld(world) - (int)SnapCamera(camera);
}
