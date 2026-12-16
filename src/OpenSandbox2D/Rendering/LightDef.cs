namespace OpenSandbox2D.Rendering;

public readonly struct LightFlicker
{
    public float Amp { get; init; }
    public float Speed { get; init; }
}

/// <summary>World-space point light (map light or prop-attached).</summary>
public sealed class LightDef
{
    public float X { get; }
    public float Y { get; }
    public float Radius { get; }
    public float ColorR { get; }
    public float ColorG { get; }
    public float ColorB { get; }
    public float Intensity { get; }
    public LightFlicker? Flicker { get; }
    public bool NightOnly { get; }

    public LightDef(
        float x,
        float y,
        float radius,
        float colorR,
        float colorG,
        float colorB,
        float intensity,
        LightFlicker? flicker = null,
        bool nightOnly = false)
    {
        X = x;
        Y = y;
        Radius = Math.Max(1f, radius);
        ColorR = colorR;
        ColorG = colorG;
        ColorB = colorB;
        Intensity = Math.Max(0f, intensity);
        Flicker = flicker;
        NightOnly = nightOnly;
    }
}

public enum MapLightingMode
{
    Outdoor,
    Indoor
}

public sealed class MapLightingSettings
{
    public MapLightingMode Mode { get; }
    public float? AmbientR { get; }
    public float? AmbientG { get; }
    public float? AmbientB { get; }
    public float? Intensity { get; }

    public MapLightingSettings(
        MapLightingMode mode,
        float? ambientR = null,
        float? ambientG = null,
        float? ambientB = null,
        float? intensity = null)
    {
        Mode = mode;
        AmbientR = ambientR;
        AmbientG = ambientG;
        AmbientB = ambientB;
        Intensity = intensity;
    }

    public static MapLightingSettings DefaultForMapId(string mapId)
    {
        var indoor = mapId.StartsWith("interior", StringComparison.OrdinalIgnoreCase);
        return new MapLightingSettings(indoor ? MapLightingMode.Indoor : MapLightingMode.Outdoor);
    }
}

public static class LightCulling
{
    /// <summary>
    /// True if the light circle intersects the camera view rect (view in world pixels).
    /// </summary>
    public static bool IsVisible(
        float lightX,
        float lightY,
        float radius,
        float viewX,
        float viewY,
        float viewW,
        float viewH)
    {
        var closestX = Math.Clamp(lightX, viewX, viewX + viewW);
        var closestY = Math.Clamp(lightY, viewY, viewY + viewH);
        var dx = lightX - closestX;
        var dy = lightY - closestY;
        return dx * dx + dy * dy <= radius * radius;
    }
}
