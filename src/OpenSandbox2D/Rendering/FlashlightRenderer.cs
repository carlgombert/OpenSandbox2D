using OpenSandbox2D.Arena;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering;

/// <summary>
/// Two-pass virtual-resolution renderer for Flashlight Arena mode:
/// - Renders static props &amp; map details dimly in the dark, brightly inside the raycasted cone.
/// - Masks characters and gunfire strictly to the viewer's unobstructed flashlight cone
///   using palette colors, 4x4 Bayer dithering, and BlendState alpha compositing (no custom shaders).
/// </summary>
public sealed class FlashlightRenderer : IDisposable
{
    private static readonly BlendState MultiplyBlend = new()
    {
        ColorSourceBlend = Blend.Zero,
        ColorDestinationBlend = Blend.SourceColor,
        ColorBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add
    };

    /// <summary>Overwrites destination alpha with source alpha while leaving destination RGB untouched.</summary>
    private static readonly BlendState WriteAlphaMaskBlend = new()
    {
        ColorSourceBlend = Blend.Zero,
        ColorDestinationBlend = Blend.One,
        ColorBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.One,
        AlphaDestinationBlend = Blend.Zero,
        AlphaBlendFunction = BlendFunction.Add
    };

    /// <summary>Straight-alpha blend over an opaque background, preserving destination alpha = 1.</summary>
    private static readonly BlendState CompositeFlashlightBlend = new()
    {
        ColorSourceBlend = Blend.SourceAlpha,
        ColorDestinationBlend = Blend.InverseSourceAlpha,
        ColorBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add
    };

    private readonly int _width;
    private readonly int _height;
    private readonly RenderTarget2D _envTarget;
    private readonly Texture2D _coneLightTex;
    private readonly Texture2D _visMaskTex;
    private readonly byte[] _beamLevels;
    private readonly byte[] _visLevels;
    private readonly Color[] _lightPixels;
    private readonly Color[] _visPixels;
    private readonly FlashlightRayHit[] _coneHits = new FlashlightRayHit[ArenaFlashlight.ConeRayCount];
    private readonly FlashlightRayHit[] _spillHits = new FlashlightRayHit[ArenaFlashlight.SpillRayCount];
    private readonly FlashlightRayHit[] _huntedConeHits = new FlashlightRayHit[96];
    private readonly List<WorldSolidBox> _nearbyBoxes = new(64);
    private bool _disposed;

    public RenderTarget2D EnvTarget => _envTarget;

    public FlashlightRenderer(GraphicsDevice device, int width, int height)
    {
        _width = width;
        _height = height;
        _envTarget = new RenderTarget2D(
            device,
            width,
            height,
            false,
            SurfaceFormat.Color,
            DepthFormat.None,
            0,
            RenderTargetUsage.PreserveContents);
        _coneLightTex = new Texture2D(device, width, height, false, SurfaceFormat.Color);
        _visMaskTex = new Texture2D(device, width, height, false, SurfaceFormat.Color);

        int count = width * height;
        _beamLevels = new byte[count];
        _visLevels = new byte[count];
        _lightPixels = new Color[count];
        _visPixels = new Color[count];
    }

    /// <summary>
    /// Traces the viewer's flashlight cone against map walls &amp; solid cover and uploads the
    /// lightmap and visibility mask textures for this frame. <paramref name="otherBeams"/> are the
    /// viewer's teammates' flashlights (enemies' are never passed): each lights the ground ahead of it and a small
    /// glow around its holder, so teammates stay visible in the dark.
    /// </summary>
    public void PrepareFrame(
        TileMap map,
        NavGrid nav,
        float camX,
        float camY,
        float originX,
        float originY,
        float aimAngle,
        bool beamActive,
        IReadOnlyList<(float X, float Y, float AimAngle)>? otherBeams = null)
    {
        if (beamActive)
        {
            ArenaFlashlight.TraceFans(
                map,
                nav.IsBulletBlockedTile,
                originX,
                originY,
                aimAngle,
                _coneHits,
                _spillHits,
                _nearbyBoxes);
        }

        ArenaFlashlight.RasterizeMasks(
            _width,
            _height,
            camX,
            camY,
            originX,
            originY,
            aimAngle,
            beamActive,
            _coneHits,
            _spillHits,
            _beamLevels,
            _visLevels);

        if (otherBeams is not null)
        {
            for (int b = 0; b < otherBeams.Count; b++)
            {
                var (bx, by, bAim) = otherBeams[b];
                ArenaFlashlight.TraceConeOnly(
                    map, nav.IsBulletBlockedTile, bx, by, bAim, _huntedConeHits, _nearbyBoxes);
                ArenaFlashlight.AddConeLightMax(
                    _width, _height, camX, camY, bx, by, bAim, _huntedConeHits, _beamLevels, intensityScale: 0.72f);
                // The teammate holding it stays visible: a soft glow around them, lit and unmasked.
                ArenaFlashlight.AddSoftHaloMax(
                    _width, _height, camX, camY, bx, by - 5f, radius: 24f, peakIntensity: 0.85f, _beamLevels);
                ArenaFlashlight.AddSoftHaloMax(
                    _width, _height, camX, camY, bx, by - 5f, radius: 22f, peakIntensity: 1.0f, _visLevels);
            }
        }

        // Dark ambient from Palette: genuinely dark outside the beam while props & map details remain faintly discernible.
        Color darkAmbient = Color.Lerp(Palette.Named("coal"), Palette.Named("night"), 0.62f);
        darkAmbient.A = 255;
        Color beamWarm = Palette.Named("cream");
        Color beamCore = Palette.Named("ivory");

        int total = _beamLevels.Length;
        for (int i = 0; i < total; i++)
        {
            byte bl = _beamLevels[i];
            if (bl == 0)
            {
                _lightPixels[i] = darkAmbient;
            }
            else
            {
                float t = bl / 255f;
                Color lit = Color.Lerp(beamWarm, beamCore, t);
                Color c = Color.Lerp(darkAmbient, lit, t);
                c.A = 255;
                _lightPixels[i] = c;
            }

            byte vl = _visLevels[i];
            _visPixels[i] = vl == 0 ? Color.Transparent : new Color((byte)255, (byte)255, (byte)255, vl);
        }

        _coneLightTex.SetData(_lightPixels);
        _visMaskTex.SetData(_visPixels);
    }

    /// <summary>
    /// Builds the Manhunt Hunter (Piggy) dark-vision lightmap: the arena stays dark at night,
    /// Piggy gets a soft self-halo, every living Hunted gets a predatory visibility highlight halo,
    /// and every living Hunted's flashlight cone is raycasted so Piggy sees their beams sweeping the dark.
    /// No entity/gunfire masking is applied to Piggy's view.
    /// </summary>
    public void PrepareHunterVisionFrame(
        TileMap map,
        NavGrid nav,
        float camX,
        float camY,
        float hunterX,
        float hunterY,
        bool hunterAlive,
        IReadOnlyList<(float X, float Y, float AimAngle)> huntedBeams)
    {
        Array.Clear(_beamLevels);
        Array.Clear(_visLevels);

        if (hunterAlive)
        {
            ArenaFlashlight.AddSoftHaloMax(
                _width, _height, camX, camY, hunterX, hunterY - 5f,
                radius: 34f, peakIntensity: 0.80f, _beamLevels);
        }

        for (int b = 0; b < huntedBeams.Count; b++)
        {
            var (hx, hy, hAim) = huntedBeams[b];
            ArenaFlashlight.TraceConeOnly(
                map, nav.IsBulletBlockedTile, hx, hy, hAim, _huntedConeHits, _nearbyBoxes);
            ArenaFlashlight.AddConeLightMax(
                _width, _height, camX, camY, hx, hy, hAim, _huntedConeHits, _beamLevels, intensityScale: 0.86f);
            ArenaFlashlight.AddSoftHaloMax(
                _width, _height, camX, camY, hx, hy - 5f,
                radius: 26f, peakIntensity: 0.90f, _visLevels);
        }

        Color darkAmbient = Color.Lerp(Palette.Named("coal"), Palette.Named("night"), 0.72f);
        darkAmbient.A = 255;
        Color beamWarm = Palette.Named("cream");
        Color beamCore = Palette.Named("ivory");
        Color preyGlow = Color.Lerp(Palette.Named("ivory"), Palette.Named("coral"), 0.28f);

        int total = _beamLevels.Length;
        for (int i = 0; i < total; i++)
        {
            byte bl = _beamLevels[i];
            byte pl = _visLevels[i];
            if (bl == 0 && pl == 0)
            {
                _lightPixels[i] = darkAmbient;
                continue;
            }

            Color c = darkAmbient;
            if (bl > 0)
            {
                float t = bl / 255f;
                Color lit = Color.Lerp(beamWarm, beamCore, t);
                c = Color.Lerp(darkAmbient, lit, t);
            }

            if (pl > 0)
            {
                float pt = pl / 255f;
                Color prey = Color.Lerp(darkAmbient, preyGlow, pt);
                c = new Color(
                    Math.Max(c.R, prey.R),
                    Math.Max(c.G, prey.G),
                    Math.Max(c.B, prey.B),
                    (byte)255);
            }

            c.A = 255;
            _lightPixels[i] = c;
        }

        _coneLightTex.SetData(_lightPixels);
    }

    /// <summary>Multiplies the current flashlight lightmap (dark ambient + beam) onto <paramref name="target"/>.</summary>
    public void ApplyLight(GraphicsDevice gd, SpriteBatch sb, RenderTarget2D target)
    {
        gd.SetRenderTarget(target);
        sb.Begin(samplerState: SamplerState.PointClamp, blendState: MultiplyBlend);
        sb.Draw(_coneLightTex, Vector2.Zero, Color.White);
        sb.End();
    }

    /// <summary>
    /// Masks <paramref name="sceneTarget"/> (full world + characters + gunfire glow) by the strict
    /// flashlight cone visibility mask and composites it over <see cref="EnvTarget"/> (dim props &amp; map),
    /// writing the final opaque image back into <paramref name="sceneTarget"/>.
    /// </summary>
    public void CompositeMaskedScene(GraphicsDevice gd, SpriteBatch sb, RenderTarget2D sceneTarget)
    {
        gd.SetRenderTarget(sceneTarget);
        sb.Begin(samplerState: SamplerState.PointClamp, blendState: WriteAlphaMaskBlend);
        sb.Draw(_visMaskTex, Vector2.Zero, Color.White);
        sb.End();

        gd.SetRenderTarget(_envTarget);
        sb.Begin(samplerState: SamplerState.PointClamp, blendState: CompositeFlashlightBlend);
        sb.Draw(sceneTarget, Vector2.Zero, Color.White);
        sb.End();

        gd.SetRenderTarget(sceneTarget);
        sb.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.Opaque);
        sb.Draw(_envTarget, Vector2.Zero, Color.White);
        sb.End();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _envTarget.Dispose();
        _coneLightTex.Dispose();
        _visMaskTex.Dispose();
    }
}
