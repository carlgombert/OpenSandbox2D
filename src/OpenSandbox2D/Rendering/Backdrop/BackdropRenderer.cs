using OpenSandbox2D.Seasons;
using OpenSandbox2D.Weather;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Rendering.Backdrop;

/// <summary>
/// Draws a map's backdrop behind the finished, lit world. The world leaves its sky rows transparent;
/// the backdrop is painted into its own target (sky, stars, moon, clouds, then land far to near) and
/// laid under the world with a destination-alpha blend, so trees and people in front keep their lighting
/// while the sky keeps its own day, dusk and night colors.
/// </summary>
public sealed class BackdropRenderer : IDisposable
{
    /// <summary>Fills only where the destination is still transparent.</summary>
    private static readonly BlendState Behind = new()
    {
        ColorSourceBlend = Blend.InverseDestinationAlpha,
        ColorDestinationBlend = Blend.One,
        ColorBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.InverseDestinationAlpha,
        AlphaDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add
    };

    private readonly GraphicsDevice _device;
    private readonly Texture2D _pixel;
    private readonly int _viewW;
    private readonly int _viewH;
    private readonly Dictionary<(string Id, int Horizon), Baked> _baked = new();
    private RenderTarget2D? _target;
    private Season _season = Season.Summer;

    public BackdropCatalog Catalog { get; private set; }

    public Season CurrentSeason
    {
        get => _season;
        set
        {
            if (_season == value)
                return;
            _season = value;
            foreach (var b in _baked.Values)
                b.Dispose();
            _baked.Clear();
        }
    }

    public BackdropRenderer(GraphicsDevice device, BackdropCatalog catalog, Texture2D whitePixel, int viewW, int viewH)
    {
        _device = device;
        Catalog = catalog;
        _pixel = whitePixel;
        _viewW = viewW;
        _viewH = viewH;
    }

    /// <summary>Swap in edited backdrops (F5 reload); textures rebake on next draw.</summary>
    public void Reload(BackdropCatalog catalog)
    {
        Catalog = catalog;
        foreach (var b in _baked.Values)
            b.Dispose();
        _baked.Clear();
    }

    /// <summary>True when this map's sky is on screen (the world should clear to transparent).</summary>
    public bool Shows(TileMap map, float cameraY) =>
        map.Backdrop is { } b &&
        Catalog.TryGet(b.Id, out _) &&
        b.HorizonPixel(map.TileSize) - PixelSnap.SnapCamera(cameraY) > 0;

    public void DrawBehind(
        SpriteBatch sb,
        RenderTarget2D sceneTarget,
        TileMap map,
        float cameraX,
        float cameraY,
        float hour,
        float seconds,
        WeatherFrame? weather = null)
    {
        if (map.Backdrop is not { } backdrop || !Catalog.TryGet(backdrop.Id, out var def))
            return;
        var camX = (int)PixelSnap.SnapCamera(cameraX);
        var camY = (int)PixelSnap.SnapCamera(cameraY);
        var horizonPx = backdrop.HorizonPixel(map.TileSize);
        var horizon = horizonPx - camY;
        if (horizon <= -RidgePainter.Below)
            return;

        var baked = Bake(def, horizonPx + RidgePainter.Below);
        _target ??= new RenderTarget2D(_device, _viewW, _viewH);
        _device.SetRenderTarget(_target);
        _device.Clear(Color.Transparent);
        sb.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        Paint(sb, def, baked, camX, camY, horizon, hour, seconds, weather ?? WeatherFrame.Calm);
        sb.End();

        _device.SetRenderTarget(sceneTarget);
        sb.Begin(samplerState: SamplerState.PointClamp, blendState: Behind);
        sb.Draw(_target, Vector2.Zero, Color.White);
        sb.End();
    }

    private void Paint(SpriteBatch sb, BackdropDef def, Baked baked, int camX, int camY, int horizon, float hour, float seconds, in WeatherFrame w)
    {
        var weights = SkyPhase.At(hour);
        var (duskAlpha, nightAlpha) = SkyPhase.LayerAlphas(weights);
        var skyTop = -camY;
        // Everything is painted a few rows past the horizon; the ground's lip covers the overlap.
        var floor = horizon + RidgePainter.Below;
        var cloud = Math.Clamp(w.Cloud, 0f, 1f);
        var fog = Math.Clamp(w.Fog, 0f, 1f);
        var flash = Math.Clamp(w.Flash, 0f, 1f);

        // Sky: day, then dusk and night washed over it.
        DrawSky(sb, baked.Day, skyTop, floor, 1f);
        if (baked.Dusk is { } dusk && duskAlpha > 0.003f && weights.Day + weights.Dusk > 0.003f)
            DrawSky(sb, dusk, skyTop, floor, duskAlpha);
        if (baked.Night is { } night && nightAlpha > 0.003f)
            DrawSky(sb, night, skyTop, floor, nightAlpha);

        // Overcast / storm cloud deck washes over the clear sky gradient.
        if (cloud > 0.15f)
        {
            var deckCol = w.Rain > 0.5f ? Palette.Named("storm") : Palette.Named("slate");
            var deckAlpha = Math.Clamp((cloud - 0.15f) * 0.72f, 0f, 0.68f) * (1f - weights.Night * 0.35f);
            if (floor > 0 && deckAlpha > 0.01f)
                sb.Draw(_pixel, new Rectangle(0, 0, _viewW, Math.Min(_viewH, floor)), WeatherSprites.Premul(deckCol, deckAlpha));
        }

        // Stars and moon fade out behind clouds and fog.
        var skyClear = Math.Clamp(1f - cloud * 0.9f - fog * 0.8f, 0f, 1f);
        var starAlpha = Math.Clamp(weights.Night + weights.Dusk * 0.25f, 0f, 1f) * skyClear;
        if (starAlpha > 0.01f && def.Stars is not null)
            DrawStars(sb, baked, def.Period, camX, skyTop, horizon, starAlpha, seconds);
        if (baked.Moon is { } moon && def.Moon is { } moonDef && weights.Night * skyClear > 0.01f)
        {
            var mx = (int)(moonDef.X * _viewW) - moon.Width / 2 - (int)(camX * 0.02f);
            var my = skyTop + moonDef.Y;
            if (my + moon.Height < horizon)
                sb.Draw(moon, new Rectangle(mx, my, moon.Width, moon.Height), Color.White * (weights.Night * skyClear));
        }

        // Lightning lights up the sky deck behind the ridges.
        if (flash > 0.03f && floor > 0)
            sb.Draw(_pixel, new Rectangle(0, 0, _viewW, Math.Min(_viewH, floor)), WeatherSprites.Premul(Palette.Named("frost"), flash * 0.65f));

        var (tr, tg, tb) = SkyPhase.Tint(def.Tint, hour);
        var weatherDim = 1f - cloud * 0.24f * (1f - weights.Night * 0.5f);
        var tint = new Color(
            Math.Clamp(tr * weatherDim + flash * 0.35f, 0f, 1f),
            Math.Clamp(tg * weatherDim + flash * 0.38f, 0f, 1f),
            Math.Clamp(tb * (weatherDim + cloud * 0.05f) + flash * 0.45f, 0f, 1f));

        if (baked.Clouds is { } clouds && def.Clouds is { } cd)
        {
            var cloudAlpha = Math.Clamp((1f - weights.Night * 0.55f) * (0.65f + cloud * 0.55f), 0f, 1f);
            var speedScale = 1f + MathF.Abs(w.WindX) * 2.2f;
            var off = (int)MathF.Floor(seconds * cd.Speed * speedScale - camX * cd.Parallax);
            DrawLooped(sb, clouds, off, skyTop, horizon, tint * cloudAlpha);
        }

        for (var i = 0; i < baked.Layers.Count; i++)
        {
            var layer = baked.Layers[i];
            var parallax = def.Layers[i].Parallax;
            var off = -(int)MathF.Floor(camX * parallax);
            var dim = 1f - Math.Clamp(def.Layers[i].NightDim, 0f, 1f) * weights.Night;
            var layerTint = new Color(
                Math.Clamp(tr * dim * weatherDim, 0f, 1f),
                Math.Clamp(tg * dim * weatherDim, 0f, 1f),
                Math.Clamp(tb * dim * weatherDim, 0f, 1f));
            DrawLooped(sb, layer, off, floor - layer.Height, floor, layerTint);
        }

        // Fog haze softens the distant horizon & mountains.
        if (fog > 0.05f && floor > 0)
        {
            var fogCol = weights.Night > 0.5f ? Palette.Named("slate") : Palette.Named("mist");
            sb.Draw(_pixel, new Rectangle(0, 0, _viewW, Math.Min(_viewH, floor)), WeatherSprites.Premul(fogCol, fog * 0.55f));
        }
    }

    private void DrawSky(SpriteBatch sb, Texture2D sky, int top, int horizon, float alpha)
    {
        var color = Color.White * alpha;
        // Above the map's top edge (small maps centred in the view): stretch the top row.
        if (top > 0)
            sb.Draw(sky, new Rectangle(0, 0, _viewW, top), new Rectangle(0, 0, sky.Width, 1), color);
        for (var x = 0; x < _viewW; x += sky.Width)
            DrawClipped(sb, sky, x, top, horizon, color);
    }

    private void DrawLooped(SpriteBatch sb, Texture2D tex, int offset, int top, int clipBottom, Color color)
    {
        var start = -PeriodicNoise.Mod(-offset, tex.Width);
        if (start > 0)
            start -= tex.Width;
        for (var x = start; x < _viewW; x += tex.Width)
            DrawClipped(sb, tex, x, top, clipBottom, color);
    }

    private static void DrawClipped(SpriteBatch sb, Texture2D tex, int x, int y, int clipBottom, Color color)
    {
        var h = Math.Min(tex.Height, clipBottom - y);
        if (h <= 0)
            return;
        sb.Draw(tex, new Rectangle(x, y, tex.Width, h), new Rectangle(0, 0, tex.Width, h), color);
    }

    private void DrawStars(SpriteBatch sb, Baked baked, int period, int camX, int skyTop, int horizon, float alpha, float seconds)
    {
        var shift = (int)(camX * 0.02f);
        foreach (var s in baked.Stars)
        {
            var twinkle = 0.55f + 0.45f * MathF.Sin(seconds * s.Rate + s.Phase);
            var a = alpha * (s.Bright ? 0.75f + 0.25f * twinkle : twinkle);
            var y = skyTop + s.Y;
            if (y < 0 || y >= horizon - 2)
                continue;
            for (var x = PeriodicNoise.Mod(s.X - shift, period); x < _viewW; x += period)
            {
                sb.Draw(_pixel, new Rectangle(x, y, 1, 1), s.Color * a);
                if (!s.Bright)
                    continue;
                var arm = s.Color * (a * 0.45f);
                sb.Draw(_pixel, new Rectangle(x - 1, y, 1, 1), arm);
                sb.Draw(_pixel, new Rectangle(x + 1, y, 1, 1), arm);
                sb.Draw(_pixel, new Rectangle(x, y - 1, 1, 1), arm);
                sb.Draw(_pixel, new Rectangle(x, y + 1, 1, 1), arm);
            }
        }
    }

    private Baked Bake(BackdropDef def, int horizonPx)
    {
        var key = (def.Id, horizonPx);
        if (_baked.TryGetValue(key, out var b))
            return b;

        var seed = (int)(StableHash.Of(def.Id) & 0xFFFF);
        b = new Baked
        {
            Day = Upload(SkyPainter.Gradient(def.Sky.Day, horizonPx, def.Sky.Curve)),
            Dusk = def.Sky.Dusk.Count > 0 ? Upload(SkyPainter.Gradient(def.Sky.Dusk, horizonPx, def.Sky.Curve)) : null,
            Night = def.Sky.Night.Count > 0 ? Upload(SkyPainter.Gradient(def.Sky.Night, horizonPx, def.Sky.Curve)) : null,
            Clouds = def.Clouds is { Count: > 0 } c ? Upload(SkyPainter.Clouds(c, def.Period, seed + 101)) : null,
            Moon = def.Moon is { } m ? Upload(SkyPainter.Moon(m)) : null,
            Stars = def.Stars is { } s ? SkyPainter.Stars(s, def.Period, horizonPx, seed + 202) : new List<SkyPainter.Star>()
        };
        foreach (var layer in def.Layers)
        {
            var strip = RidgePainter.Paint(layer, def.Period);
            SeasonArt.ApplyBackdropStrip(strip.Pixels, strip.Width, strip.Height, layer.Style, _season, layer.Seed);
            b.Layers.Add(Upload(strip));
        }
        _baked[key] = b;
        return b;
    }

    private Texture2D Upload(PaintedStrip strip)
    {
        var tex = new Texture2D(_device, strip.Width, strip.Height);
        tex.SetData(strip.Pixels);
        return tex;
    }

    public void Dispose()
    {
        foreach (var b in _baked.Values)
            b.Dispose();
        _baked.Clear();
        _target?.Dispose();
        _target = null;
    }

    private sealed class Baked : IDisposable
    {
        public Texture2D Day = null!;
        public Texture2D? Dusk;
        public Texture2D? Night;
        public Texture2D? Clouds;
        public Texture2D? Moon;
        public List<SkyPainter.Star> Stars = new();
        public readonly List<Texture2D> Layers = new();

        public void Dispose()
        {
            Day.Dispose();
            Dusk?.Dispose();
            Night?.Dispose();
            Clouds?.Dispose();
            Moon?.Dispose();
            foreach (var l in Layers)
                l.Dispose();
        }
    }
}
