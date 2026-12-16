using OpenSandbox2D.Casino;
using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Rasterizes a European roulette wheel in 3/4 view at any rotation, palette colors only.
/// Drawing per pixel (instead of rotating a sprite) keeps the pixel grid crisp while it spins.
/// </summary>
public sealed class RouletteWheelRaster
{
    /// <summary>Vertical squash of the wheel face (3/4 camera).</summary>
    public const float Squash = 0.74f;
    /// <summary>Normalized radius of the ball track and of the pocket floor.</summary>
    public const float TrackRadius = 0.895f;
    public const float PocketRadius = 0.715f;

    private const int SideDepth = 8;
    private const float LightAngle = -2.356f; // up-left

    private readonly Color _rimLight = Palette.Named("woodlight");
    private readonly Color _rim = Palette.Named("wood");
    private readonly Color _rimDark = Palette.Named("bark");
    private readonly Color _rimEdge = Palette.Named("trunkshadow");
    private readonly Color _track = Palette.Named("barkmid");
    private readonly Color _trackSheen = Palette.Named("barklight");
    private readonly Color _brass = Palette.Named("brass");
    private readonly Color _brassDark = Palette.Named("brassdark");
    private readonly Color _honey = Palette.Named("honey");
    private readonly Color _red = Palette.Named("crimson");
    private readonly Color _redPocket = Palette.Named("wine");
    private readonly Color _black = Palette.Named("graphite");
    private readonly Color _blackPocket = Palette.Named("coal");
    private readonly Color _green = Palette.Named("signalgreen");
    private readonly Color _greenPocket = Palette.Named("fern");
    private readonly Color _cone = Palette.Named("woodmid");
    private readonly Color _coneAlt = Palette.Named("wood");
    private readonly Color _coneLight = Palette.Named("woodlight");
    private readonly Color _side = Palette.Named("bark");
    private readonly Color _sideDark = Palette.Named("trunkshadow");
    private readonly Color _sideGrain = Palette.Named("barkmid");

    public int Width { get; }
    public int Height { get; }
    public float CenterX { get; }
    public float CenterY { get; }
    public float RadiusX { get; }
    public float RadiusY { get; }
    public Color[] Pixels { get; }

    public RouletteWheelRaster(int width)
    {
        Width = width;
        RadiusX = width / 2f - 1f;
        RadiusY = RadiusX * Squash;
        Height = (int)MathF.Ceiling(RadiusY * 2f) + SideDepth + 2;
        CenterX = width / 2f;
        CenterY = RadiusY + 1f;
        Pixels = new Color[Width * Height];
    }

    /// <summary>Position of something on the wheel face at a normalized radius and absolute angle.</summary>
    public Vector2 PointOnFace(float angle, float radius) =>
        new(CenterX + MathF.Cos(angle) * radius * RadiusX, CenterY + MathF.Sin(angle) * radius * RadiusY);

    /// <summary>Angle (relative to the wheel) at the middle of a number's pocket.</summary>
    public static float PocketCenterAngle(int number) =>
        (RouletteWheel.PocketIndexOf(number) + 0.5f) / RouletteWheel.PocketCount * MathF.Tau;

    public void Render(float wheelAngle)
    {
        Array.Clear(Pixels);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
                Pixels[y * Width + x] = Shade(x, y, wheelAngle);
        }
    }

    private Color Shade(int x, int y, float wheelAngle)
    {
        var nx = (x + 0.5f - CenterX) / RadiusX;
        var ny = (y + 0.5f - CenterY) / RadiusY;
        var r = MathF.Sqrt(nx * nx + ny * ny);

        if (r > 1f)
            return ShadeSide(x, y, nx);

        var theta = MathF.Atan2(ny, nx);
        var light = MathF.Cos(theta - LightAngle);

        if (r > 0.975f)
            return _rimEdge;
        if (r > 0.93f)
            return light > 0.45f ? _rimLight : light < -0.45f ? _rimDark : _rim;
        if (r > 0.86f)
            return light > 0.7f && r < 0.9f ? _trackSheen : _track;
        if (r > 0.845f)
            return _brassDark;

        var rel = Wrap(theta - wheelAngle);
        if (r > 0.645f)
        {
            var slot = rel / MathF.Tau * RouletteWheel.PocketCount;
            var index = Math.Clamp((int)slot, 0, RouletteWheel.PocketCount - 1);
            var frac = slot - index;
            // Separators get thinner (in angle) toward the rim so they stay ~1px wide.
            if (frac < 0.12f / r)
                return light > 0.3f ? _brass : _brassDark;

            var number = RouletteWheel.WheelOrder[index];
            var pocket = r < 0.765f;
            return RouletteWheel.ColorOf(number) switch
            {
                RouletteColor.Red => pocket ? _redPocket : _red,
                RouletteColor.Black => pocket ? _blackPocket : _black,
                _ => pocket ? _greenPocket : _green
            };
        }

        if (r > 0.61f)
            return light > 0f ? _brass : _brassDark;

        // Turret: four rotating arms with knobs.
        if (r < 0.42f)
        {
            for (var k = 0; k < 4; k++)
            {
                var armAngle = wheelAngle + k * MathF.PI / 2f;
                var d = Wrap(theta - armAngle);
                if (d > MathF.PI)
                    d = MathF.Tau - d;
                var px = d * r * RadiusX;
                if (px < 1.1f || (r > 0.33f && px < 2.2f))
                    return light > 0f ? _honey : _brass;
            }
        }

        if (r < 0.1f)
            return _honey;
        if (r < 0.2f)
            return light > 0f ? _brass : _brassDark;

        var sector = (int)(rel / MathF.Tau * 8f) % 2;
        if (light > 0.75f && r > 0.3f && r < 0.55f)
            return _coneLight;
        return sector == 0 ? _cone : _coneAlt;
    }

    private Color ShadeSide(int x, int y, float nx)
    {
        if (MathF.Abs(nx) >= 1f)
            return Color.Transparent;
        var bottom = CenterY + RadiusY * MathF.Sqrt(1f - nx * nx);
        var depth = y + 0.5f - bottom;
        if (depth <= 0f || depth > SideDepth || y + 0.5f < CenterY)
            return Color.Transparent;
        if (depth > SideDepth - 1.5f)
            return _sideDark;
        if (x % 7 == 0)
            return _sideGrain;
        return depth < 2.5f ? _side : (MathF.Abs(nx) > 0.8f ? _sideDark : _side);
    }

    private static float Wrap(float a)
    {
        a %= MathF.Tau;
        return a < 0 ? a + MathF.Tau : a;
    }
}
