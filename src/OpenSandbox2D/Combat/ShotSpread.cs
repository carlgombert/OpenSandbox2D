namespace OpenSandbox2D.Combat;

/// <summary>Pellet directions for one trigger pull. Pure.</summary>
public static class ShotSpread
{
    /// <summary>
    /// Adds one angle (radians) per pellet. The whole shot shares a center-weighted aim error
    /// inside <paramref name="spreadDegrees"/>; pellets fan evenly across
    /// <paramref name="pelletConeDegrees"/> with a little jitter so patterns never repeat.
    /// </summary>
    public static void Angles(
        float baseAngle,
        float spreadDegrees,
        int pellets,
        float pelletConeDegrees,
        Random rng,
        List<float> into)
    {
        pellets = Math.Max(1, pellets);
        var halfSpread = Weapon.DegToRad(spreadDegrees) * 0.5f;
        // Triangular distribution: most shots land near the center of the cone.
        var aimError = (float)(rng.NextDouble() - rng.NextDouble()) * halfSpread;
        var center = baseAngle + aimError;

        if (pellets == 1)
        {
            into.Add(center);
            return;
        }

        var cone = Weapon.DegToRad(pelletConeDegrees);
        var step = cone / pellets;
        for (var i = 0; i < pellets; i++)
        {
            var t = (i + 0.5f) / pellets - 0.5f;
            var jitter = ((float)rng.NextDouble() - 0.5f) * step;
            into.Add(center + t * cone + jitter);
        }
    }

    /// <summary>Largest deviation from the aim line any pellet can have, radians.</summary>
    public static float MaxDeviation(float spreadDegrees, float pelletConeDegrees, int pellets) =>
        Weapon.DegToRad(spreadDegrees) * 0.5f +
        (pellets > 1 ? Weapon.DegToRad(pelletConeDegrees) * 0.5f : 0f);
}
