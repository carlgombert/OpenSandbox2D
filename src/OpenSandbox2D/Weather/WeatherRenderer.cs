using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Weather;

/// <summary>
/// High-fidelity pixel-art weather renderer for outdoor maps (zero effects indoors):
/// wet-ground darkening &amp; sheen, growing/drying puddles with rain ripples, dynamic snow accumulation drifts,
/// drifting cloud shadows, 3-layer parallax rain/snow with 3/4 slant and ground/water splashes, layered fog banks,
/// lightning sky flashes &amp; distant bolts, and NPC umbrellas. Uses only <see cref="Palette"/> colors.
/// </summary>
public sealed class WeatherRenderer : IDisposable
{
    private const int MaxRain = 420;
    private const int MaxSnow = 260;
    private const int MaxSplashes = 180;
    private const int SnowMargin = 32;
    private const int SnowTiers = 10;

    private static readonly int[,] Bayer4 =
    {
        {  0,  8,  2, 10 },
        { 12,  4, 14,  6 },
        {  3, 11,  1,  9 },
        { 15,  7, 13,  5 }
    };

    private struct Raindrop
    {
        public float X;       // Screen-ish world X (parallax-scaled)
        public float Y;       // Current Y
        public float TargetY; // Ground impact Y (for mid-layer splashes)
        public float Speed;
        public byte Layer;    // 0 far, 1 mid (world-locked + splash), 2 near foreground
        public byte Length;
    }

    private struct Snowflake
    {
        public float X;
        public float Y;
        public float Phase;
        public float Speed;
        public byte Layer;    // 0 far, 1 mid, 2 near
        public byte Size;     // 1 or 2
    }

    private struct Splash
    {
        public float X;
        public float Y;
        public float Age;
        public float MaxAge;
        public bool Ripple;   // true = expanding water/puddle elliptical ring, false = hard/soft droplet crown
        public byte Size;
    }

    private readonly GraphicsDevice _device;
    private readonly WeatherSprites _sprites;
    private readonly TileMap _map;
    private readonly bool _isInterior;
    private readonly Func<int, int, bool> _coveredByBuilding;
    private readonly WeatherSurface[] _surfaces;
    private readonly List<PuddleSite> _puddles;

    private readonly Raindrop[] _rain = new Raindrop[MaxRain];
    private readonly Snowflake[] _snow = new Snowflake[MaxSnow];
    private readonly Splash[] _splashes = new Splash[MaxSplashes];
    private int _rainCount;
    private int _snowCount;
    private int _splashCount;

    private WeatherRng _rng;
    private float _time;
    private float _cloudOffX;
    private float _cloudOffY;
    private float _fogFarOffX;
    private float _fogNearOffX;
    private float _puddleRippleAcc;
    private float _boltAge = 99f;
    private int _boltSeed;
    private float _boltStrength;

    // Viewport-windowed dynamic snow cover cache (like WaterLayer: tiny memory, pixel-exact organic drifts).
    private Texture2D? _snowTex;
    private Color[] _snowBuf = Array.Empty<Color>();
    private int _snowOx = int.MinValue;
    private int _snowOy = int.MinValue;
    private int _snowTier = -1;

    public WeatherRenderer(
        GraphicsDevice device,
        WeatherSprites sprites,
        TileMap map,
        bool isInterior,
        Func<int, int, bool> coveredByBuilding)
    {
        _device = device;
        _sprites = sprites;
        _map = map;
        _isInterior = isInterior;
        _coveredByBuilding = coveredByBuilding;
        var mapSeed = (int)(StableHash.Of(map.Id) & 0x7FFFFFFF);
        _rng = new WeatherRng(mapSeed ^ 0x51a3c7);

        _surfaces = new WeatherSurface[map.Width * map.Height];
        if (!isInterior)
        {
            for (var ty = 0; ty < map.Height; ty++)
            for (var tx = 0; tx < map.Width; tx++)
            {
                if (coveredByBuilding(tx, ty))
                {
                    _surfaces[ty * map.Width + tx] = WeatherSurface.None;
                    continue;
                }

                var key = TileColors.KeyForId(map.TileAt(tx, ty));
                _surfaces[ty * map.Width + tx] = WeatherSurfaces.Classify(key);
            }

            _puddles = PuddleSites.Generate(
                map.Width,
                map.Height,
                map.TileSize,
                SurfaceAt,
                (tx, ty) => map.IsBlocked(tx, ty) || coveredByBuilding(tx, ty),
                mapSeed);
        }
        else
        {
            _puddles = new List<PuddleSite>();
        }
    }

    public int PuddleCount => _puddles.Count;

    public WeatherSurface SurfaceAt(int tx, int ty)
    {
        if (tx < 0 || ty < 0 || tx >= _map.Width || ty >= _map.Height)
            return WeatherSurface.None;
        return _surfaces[ty * _map.Width + tx];
    }

    public void NotifyLightning(float strength, int seed)
    {
        _boltAge = 0f;
        _boltStrength = Math.Clamp(strength, 0f, 1f);
        _boltSeed = seed;
    }

    /// <summary>Populates precipitation, splashes and ripples immediately for the current camera (harness / map enter).</summary>
    public void SeedView(float camX, float camY, int viewW, int viewH, in WeatherFrame f)
    {
        _rainCount = 0;
        _snowCount = 0;
        _splashCount = 0;
        if (_isInterior)
            return;

        var icx = PixelSnap.SnapCamera(camX);
        var icy = PixelSnap.SnapCamera(camY);

        var targetRain = TargetRainCount(f.Rain);
        for (var i = 0; i < targetRain; i++)
            SpawnRaindrop(icx, icy, viewW, viewH, f, randomY: true);

        var targetSnow = TargetSnowCount(f.Snow);
        for (var i = 0; i < targetSnow; i++)
            SpawnSnowflake(icx, icy, viewW, viewH, randomY: true);

        if (f.Rain > 0.08f)
        {
            var initialSplashes = (int)MathF.Round(Math.Clamp(f.Rain, 0f, 1f) * 48f);
            for (var i = 0; i < initialSplashes && _splashCount < MaxSplashes; i++)
            {
                var wx = icx + _rng.Range(8f, viewW - 8f);
                var wy = icy + _rng.Range(8f, viewH - 8f);
                SpawnGroundSplash(wx, wy, f.Puddles, randomAge: true);
            }

            // Guarantee visible rings on active puddles in view.
            foreach (var p in _puddles)
            {
                if (_splashCount >= MaxSplashes)
                    break;
                if (p.X < icx - 16 || p.X > icx + viewW + 16 || p.Y < icy - 12 || p.Y > icy + viewH + 12)
                    continue;
                if (PuddleSites.StageFor(in p, f.Puddles) <= 0)
                    continue;
                if (_rng.NextFloat() < 0.7f)
                {
                    AddSplash(p.X + _rng.Range(-4f, 4f), p.Y + _rng.Range(-2f, 2f), ripple: true, size: 2, randomAge: true);
                }
            }
        }
    }

    public void Update(float dt, float camX, float camY, int viewW, int viewH, in WeatherFrame f)
    {
        if (dt <= 0f)
            return;
        _time += dt;
        _boltAge += dt;
        if (_isInterior)
        {
            _rainCount = 0;
            _snowCount = 0;
            _splashCount = 0;
            return;
        }

        // Scroll cloud shadows and fog banks smoothly along the wind vector.
        var windDriftX = MathF.Abs(f.WindX) < 0.04f ? 0.14f : f.WindX;
        var windDriftY = f.WindY;
        _cloudOffX += (windDriftX * 14f + 3.5f) * dt;
        _cloudOffY += (windDriftY * 8f + 1.2f) * dt;
        _fogFarOffX += (windDriftX * 7f + 2.8f) * dt;
        _fogNearOffX += (windDriftX * 15f + 5.5f) * dt;

        var icx = PixelSnap.SnapCamera(camX);
        var icy = PixelSnap.SnapCamera(camY);

        UpdateRain(dt, icx, icy, viewW, viewH, f);
        UpdateSnow(dt, icx, icy, viewW, viewH, f);
        UpdateSplashes(dt, icx, icy, viewW, viewH, f);
    }

    /// <summary>
    /// Ground-level weather pass (outdoors only): wet darkening + specular paving sheen, growing/drying puddles,
    /// dynamic snow cover drifts, and ground splashes/water ripples. Drawn after ground/decals, before shadows/actors.
    /// </summary>
    public void DrawGround(SpriteBatch sb, Texture2D whitePixel, float camX, float camY, int viewW, int viewH, in WeatherFrame f, float daylight)
    {
        if (_isInterior)
            return;

        var icx = (int)PixelSnap.SnapCamera(camX);
        var icy = (int)PixelSnap.SnapCamera(camY);
        var ts = _map.TileSize;
        var startTx = Math.Max(0, icx / ts);
        var startTy = Math.Max(0, icy / ts);
        var endTx = Math.Min(_map.Width - 1, (icx + viewW) / ts);
        var endTy = Math.Min(_map.Height - 1, (icy + viewH) / ts);

        // 1) Wet-ground darkening + subtle specular sheen on hard paving.
        if (f.Wetness > 0.02f)
            DrawWetGround(sb, whitePixel, icx, icy, ts, startTx, startTy, endTx, endTy, f, daylight);

        // 2) Growing / drying puddles (clear reflective on hard stone, muddy on earth/gravel).
        if (f.Puddles > 0.02f && _puddles.Count > 0)
            DrawPuddles(sb, icx, icy, viewW, viewH, f, daylight);

        // 3) Dynamic snow accumulation overlay (pixel-exact organic drifts, never on water or buildings).
        if (f.SnowCover > 0.03f)
            DrawSnowCover(sb, icx, icy, viewW, viewH, f.SnowCover);

        // 4) Rain splashes & expanding elliptical water/puddle ripples.
        if (_splashCount > 0)
            DrawSplashes(sb, whitePixel, icx, icy, viewW, viewH, f);
    }

    /// <summary>
    /// Drifting cloud shadows across outdoor ground, roofs, trees, and people.
    /// Drawn after Y-sorted world so shadows sweep naturally over everything under the sky.
    /// </summary>
    public void DrawCloudShadows(SpriteBatch sb, float camX, float camY, int viewW, int viewH, in WeatherFrame f, float rawDaylight)
    {
        if (_isInterior)
            return;
        // Cloud shadows require sunlight peeking between clouds: strongest at 0.25..0.85 cloud in daylight.
        var cloud = Math.Clamp(f.Cloud, 0f, 1f);
        var sun = Math.Clamp((rawDaylight - 0.18f) / 0.65f, 0f, 1f);
        if (sun <= 0.02f || cloud <= 0.04f)
            return;

        var contrast = cloud < 0.75f
            ? Math.Clamp(cloud / 0.52f, 0f, 1f)
            : 1f - Math.Clamp((cloud - 0.75f) / 0.25f, 0f, 0.50f);
        var alpha = contrast * sun * 0.30f * (1f - f.Flash * 0.85f);
        if (alpha <= 0.008f)
            return;

        var tex = _sprites.CloudShadows;
        var icx = (int)PixelSnap.SnapCamera(camX);
        var icy = (int)PixelSnap.SnapCamera(camY);
        var ox = Mod(icx - (int)MathF.Floor(_cloudOffX), tex.Width);
        var oy = Mod(icy - (int)MathF.Floor(_cloudOffY), tex.Height);
        var tint = Color.White * alpha;

        for (var y = -oy; y < viewH; y += tex.Height)
        for (var x = -ox; x < viewW; x += tex.Width)
            sb.Draw(tex, new Vector2(x, y), tint);
    }

    /// <summary>
    /// Layered precipitation (3 parallax depth bands with 3/4 wind slant) and drifting fog banks.
    /// Drawn in world pass so street lamps naturally illuminate rain, snow, and mist at night.
    /// </summary>
    public void DrawAir(SpriteBatch sb, Texture2D whitePixel, float camX, float camY, int viewW, int viewH, in WeatherFrame f, float daylight)
    {
        if (_isInterior)
            return;

        var icx = (int)PixelSnap.SnapCamera(camX);
        var icy = (int)PixelSnap.SnapCamera(camY);

        // Far fog bank sits behind foreground precipitation for layered depth.
        if (f.Fog > 0.03f)
            DrawFogLayer(sb, _sprites.FogFar, icx, icy, viewW, viewH, _fogFarOffX, parallax: 0.55f, yAmp: 3f, alpha: f.Fog * 0.36f, daylight);

        if (_rainCount > 0 && f.Rain > 0.01f)
            DrawRain(sb, whitePixel, icx, icy, viewW, viewH, f);

        if (_snowCount > 0 && f.Snow > 0.01f)
            DrawSnow(sb, whitePixel, icx, icy, viewW, viewH, f);

        // Near wispy fog bank + soft distance mist veil.
        if (f.Fog > 0.03f)
        {
            DrawFogLayer(sb, _sprites.FogNear, icx, icy, viewW, viewH, _fogNearOffX, parallax: 0.90f, yAmp: 5f, alpha: f.Fog * 0.44f, daylight);
            var hazeColor = daylight > 0.35f ? Palette.Named("mist") : Palette.Named("slate");
            sb.Draw(whitePixel, new Rectangle(0, 0, viewW, viewH), WeatherSprites.Premul(hazeColor, f.Fog * 0.18f));
        }
    }

    /// <summary>
    /// Unlit post-lighting weather accents: lightning sky-sheet flash + brief distant jagged bolt,
    /// and a subtle unlit fog lift so deep fog remains misty even at night.
    /// </summary>
    public void DrawPostLight(SpriteBatch sb, Texture2D whitePixel, int viewW, int viewH, float camY, in WeatherFrame f, float daylight)
    {
        if (_isInterior)
            return;

        // Subtle atmospheric fog lift at night/dusk so fog banks never vanish into pitch black.
        if (f.Fog > 0.15f)
        {
            var mist = daylight > 0.4f ? Palette.Named("cloud") : Palette.Named("coolgrey");
            var a = f.Fog * (0.06f + (1f - Math.Clamp(daylight, 0f, 1f)) * 0.08f);
            sb.Draw(whitePixel, new Rectangle(0, 0, viewW, viewH), WeatherSprites.Premul(mist, a));
        }

        // Brief lightning flash illumination; jagged sky bolt only renders on maps with an open sky backdrop.
        if (f.Flash > 0.03f)
        {
            var flashCol = Palette.Named("frost");
            sb.Draw(whitePixel, new Rectangle(0, 0, viewW, viewH), WeatherSprites.Premul(flashCol, f.Flash * 0.24f));

            if (_map.Backdrop is not null && _boltAge < 0.24f && _boltStrength > 0.25f)
            {
                var horizon = Math.Min(viewH, _map.Backdrop.HorizonPixel(_map.TileSize) - (int)PixelSnap.SnapCamera(camY));
                if (horizon > 24)
                    DrawLightningBolt(sb, whitePixel, viewW, horizon, f.Flash);
            }
        }
    }

    /// <summary>Draws a crisp 3/4 pixel-art umbrella above an outdoor NPC's head when it is raining.</summary>
    public void DrawNpcUmbrella(
        SpriteBatch sb,
        string npcId,
        float worldX,
        float worldY,
        float bodyW,
        float bodyH,
        float camX,
        float camY,
        in WeatherFrame f,
        int lift = 0)
    {
        if (_isInterior || f.Rain < 0.22f)
            return;

        var tex = _sprites.GetUmbrella(npcId);
        // Lean the umbrella 1px into the wind during gusts.
        var windLean = Math.Clamp((int)MathF.Round(f.WindX * 1.1f), -1, 1);
        var sx = PixelSnap.ToScreen(worldX + bodyW * 0.5f - tex.Width * 0.5f, camX) + windLean;
        var sy = PixelSnap.ToScreen(worldY + bodyH - 27f - lift, camY);
        sb.Draw(tex, new Rectangle(sx, sy, tex.Width, tex.Height), Color.White);
    }

    // ------------------------------------------------------------------ Ground passes

    private void DrawWetGround(
        SpriteBatch sb,
        Texture2D whitePixel,
        int icx,
        int icy,
        int ts,
        int startTx,
        int startTy,
        int endTx,
        int endTy,
        in WeatherFrame f,
        float daylight)
    {
        var wet = Math.Clamp(f.Wetness, 0f, 1f);
        var darkTint = Palette.Named("abyss");
        var sheenBase = f.Flash > 0.15f
            ? Palette.Named("frost")
            : daylight < 0.45f
                ? Palette.Named("lamplight")
                : Palette.Named("ice");
        var tick = (int)(_time * 4f);

        for (var ty = startTy; ty <= endTy; ty++)
        for (var tx = startTx; tx <= endTx; tx++)
        {
            var surf = SurfaceAt(tx, ty);
            if (surf is WeatherSurface.None or WeatherSurface.Water)
                continue;

            var darkAlpha = surf switch
            {
                WeatherSurface.Hard => wet * 0.18f,
                WeatherSurface.Soft => wet * 0.15f,
                WeatherSurface.Plant => wet * 0.08f,
                _ => 0f
            };

            var sx = tx * ts - icx;
            var sy = ty * ts - icy;
            if (darkAlpha > 0.008f)
                sb.Draw(whitePixel, new Rectangle(sx, sy, ts, ts), WeatherSprites.Premul(darkTint, darkAlpha));

            // Crisp specular wet-stone sheen flecks on hard paving (cobble, plaza, sidewalk, asphalt, platform).
            if (surf == WeatherSurface.Hard && wet > 0.25f)
            {
                var h = PuddleSites.Hash(tx, ty, 3137);
                if (PuddleSites.Unit(h) < 0.34f * wet)
                {
                    var shimmer = ((h >> 8) + (uint)tick) % 6;
                    if (shimmer < 2 || f.Flash > 0.2f)
                    {
                        var ox = (int)((h >> 12) % (uint)(ts - 3)) + 1;
                        var oy = (int)((h >> 16) % (uint)(ts - 2)) + 1;
                        var gw = (h & 1) == 0 ? 2 : 3;
                        var a = (0.18f + 0.18f * wet + f.Flash * 0.35f) * (shimmer == 0 ? 1f : 0.65f);
                        sb.Draw(whitePixel, new Rectangle(sx + ox, sy + oy, gw, 1), WeatherSprites.Premul(sheenBase, a));
                    }
                }
            }
        }
    }

    private void DrawPuddles(SpriteBatch sb, int icx, int icy, int viewW, int viewH, in WeatherFrame f, float daylight)
    {
        // Slightly cool puddle tint under heavy cloud; bright flash glint during lightning.
        var baseTint = f.Flash > 0.12f
            ? Color.Lerp(Color.White, Palette.Named("frost"), Math.Clamp(f.Flash * 0.7f, 0f, 0.7f))
            : daylight < 0.35f
                ? Color.Lerp(Palette.Named("slate"), Color.White, 0.55f)
                : Color.White;

        foreach (var p in _puddles)
        {
            var stage = PuddleSites.StageFor(in p, f.Puddles);
            if (stage <= 0)
                continue;
            var sx = (int)MathF.Floor(p.X) - icx;
            var sy = (int)MathF.Floor(p.Y) - icy;
            if (sx < -24 || sx > viewW + 24 || sy < -16 || sy > viewH + 16)
                continue;

            var tex = _sprites.GetPuddle(p.Shape, stage, p.Muddy);
            var dx = sx - tex.Width / 2;
            var dy = sy - tex.Height / 2;
            // Fade in smoothly as puddle crosses its threshold so puddles never pop abruptly.
            var edgeFade = Math.Clamp((f.Puddles - p.Threshold) / 0.08f, 0f, 1f);
            sb.Draw(tex, new Vector2(dx, dy), baseTint * edgeFade);
        }
    }

    private void DrawSnowCover(SpriteBatch sb, int icx, int icy, int viewW, int viewH, float snowCover)
    {
        var tier = Math.Clamp((int)MathF.Ceiling(snowCover * SnowTiers), 1, SnowTiers);
        var w = viewW + SnowMargin;
        var h = viewH + SnowMargin;
        if (_snowTex is null || _snowTex.Width != w || _snowTex.Height != h)
        {
            _snowTex?.Dispose();
            _snowTex = new Texture2D(_device, w, h);
            _snowBuf = new Color[w * h];
            _snowTier = -1;
        }

        var ox = (int)MathF.Floor(icx / (float)SnowMargin) * SnowMargin;
        var oy = (int)MathF.Floor(icy / (float)SnowMargin) * SnowMargin;
        if (ox != _snowOx || oy != _snowOy || tier != _snowTier)
        {
            BakeSnowWindow(ox, oy, w, h, tier / (float)SnowTiers);
            _snowTex.SetData(_snowBuf);
            _snowOx = ox;
            _snowOy = oy;
            _snowTier = tier;
        }

        sb.Draw(_snowTex, new Vector2(ox - icx, oy - icy), Color.White);
    }

    private void BakeSnowWindow(int ox, int oy, int w, int h, float cover)
    {
        Array.Clear(_snowBuf);
        var ts = _map.TileSize;
        var snowLight = Palette.White;
        var snowMid = Palette.Named("frost");
        var snowCool = Palette.Named("ice");
        var snowShadow = Palette.Named("mist");

        for (var y = 0; y < h; y++)
        {
            var wy = oy + y;
            var ty = wy >= 0 ? wy / ts : -1;
            var row = y * w;
            for (var x = 0; x < w; x++)
            {
                var wx = ox + x;
                var tx = wx >= 0 ? wx / ts : -1;
                var surf = SurfaceAt(tx, ty);
                if (surf is WeatherSurface.None or WeatherSurface.Water)
                    continue;

                // Snow settles fastest on grass/soil and slightly slower on trampled stone paving.
                var localCover = surf switch
                {
                    WeatherSurface.Plant => cover * 1.12f,
                    WeatherSurface.Soft => cover * 1.04f,
                    WeatherSurface.Hard => cover * 0.86f,
                    _ => 0f
                };

                // Multi-scale organic drift noise so snow gathers in crisp natural patches, not flat squares.
                var nLarge = ValueNoise(wx * 0.055f, wy * 0.07f, 6101);
                var nSmall = ValueNoise(wx * 0.19f, wy * 0.22f, 8219);
                var drift = nLarge * 0.68f + nSmall * 0.32f;

                // Threshold shifts down as cover rises from 0 -> 1.
                var thresh = 1.02f - localCover * 0.96f;
                var depth = drift - thresh;
                if (depth <= 0f)
                    continue;

                var bayer = (Bayer4[wy & 3, wx & 3] + 0.5f) / 16f;
                if (depth < 0.08f && depth / 0.08f < bayer)
                    continue;

                // Shade with crisp snow ramp: upper-left crest is pure white, shadow rim is ice/mist.
                Color c;
                if (depth > 0.28f)
                    c = (nSmall > 0.58f) ? snowLight : snowMid;
                else if (depth > 0.13f)
                    c = snowMid;
                else if (depth > 0.05f)
                    c = snowCool;
                else
                    c = WeatherSprites.Premul(snowShadow, 0.72f);

                _snowBuf[row + x] = c;
            }
        }
    }

    private void DrawSplashes(SpriteBatch sb, Texture2D whitePixel, int icx, int icy, int viewW, int viewH, in WeatherFrame f)
    {
        var crownCol = f.Flash > 0.2f ? Palette.White : Palette.Named("ice");
        var ringBright = Palette.Named("foam");
        var ringDim = Palette.Named("waterlight");

        for (var i = 0; i < _splashCount; i++)
        {
            ref readonly var s = ref _splashes[i];
            var sx = (int)MathF.Floor(s.X) - icx;
            var sy = (int)MathF.Floor(s.Y) - icy;
            if (sx < -10 || sx > viewW + 10 || sy < -8 || sy > viewH + 8)
                continue;

            var u = Math.Clamp(s.Age / s.MaxAge, 0f, 1f);
            if (s.Ripple)
            {
                // Expanding 2:1 elliptical pixel ring on water or puddle surface.
                var rx = 1 + (int)MathF.Round(u * (3 + s.Size * 2));
                var ry = Math.Max(1, rx / 2);
                var alpha = (1f - u) * 0.72f;
                var col = WeatherSprites.Premul(u < 0.35f ? ringBright : ringDim, alpha);
                DrawPixelEllipse(sb, whitePixel, sx, sy, rx, ry, col);
            }
            else
            {
                // 3-frame pixel splash crown on stone/dirt/grass.
                var alpha = (1f - u) * 0.85f;
                var col = WeatherSprites.Premul(crownCol, alpha);
                if (u < 0.33f)
                {
                    sb.Draw(whitePixel, new Rectangle(sx, sy, 2, 1), col);
                    sb.Draw(whitePixel, new Rectangle(sx, sy - 1, 1, 1), col);
                }
                else if (u < 0.7f)
                {
                    sb.Draw(whitePixel, new Rectangle(sx - 1, sy - 2, 1, 1), col);
                    sb.Draw(whitePixel, new Rectangle(sx + 1, sy - 2, 1, 1), col);
                    sb.Draw(whitePixel, new Rectangle(sx, sy, 1, 1), col);
                }
                else
                {
                    sb.Draw(whitePixel, new Rectangle(sx - 2, sy - 1, 1, 1), col);
                    sb.Draw(whitePixel, new Rectangle(sx + 2, sy - 1, 1, 1), col);
                }
            }
        }
    }

    private static void DrawPixelEllipse(SpriteBatch sb, Texture2D pixel, int cx, int cy, int rx, int ry, Color col)
    {
        if (rx <= 1)
        {
            sb.Draw(pixel, new Rectangle(cx - 1, cy, 3, 1), col);
            return;
        }

        // Top & bottom horizontal runs + left/right end caps (authentic crisp 3/4 ripple ring).
        var span = Math.Max(1, rx - 1);
        sb.Draw(pixel, new Rectangle(cx - span, cy - ry, span * 2 + 1, 1), col);
        sb.Draw(pixel, new Rectangle(cx - span, cy + ry, span * 2 + 1, 1), col);
        sb.Draw(pixel, new Rectangle(cx - rx, cy - Math.Max(0, ry - 1), 1, Math.Max(1, ry * 2 - 1)), col);
        sb.Draw(pixel, new Rectangle(cx + rx, cy - Math.Max(0, ry - 1), 1, Math.Max(1, ry * 2 - 1)), col);
    }

    // ------------------------------------------------------------------ Air passes

    private void DrawRain(SpriteBatch sb, Texture2D whitePixel, int icx, int icy, int viewW, int viewH, in WeatherFrame f)
    {
        // Slant dx/dy follows WindX cleanly in 3/4 view (positive WindX tilts streaks down-right).
        var slantSlope = Math.Clamp(f.WindX * 0.50f, -0.68f, 0.68f);
        var farCol = Palette.Named("horizon");
        var midCol = Palette.Named("waterlight");
        var nearCol = f.Flash > 0.2f ? Palette.White : Palette.Named("frost");

        for (var i = 0; i < _rainCount; i++)
        {
            ref readonly var d = ref _rain[i];
            var parallax = d.Layer switch { 0 => 0.82f, 2 => 1.18f, _ => 1.0f };
            var sx = (int)MathF.Floor(d.X - icx * parallax);
            var sy = (int)MathF.Floor(d.Y - icy * parallax);
            if (sx < -12 || sx > viewW + 12 || sy < -16 || sy > viewH + 12)
                continue;

            var len = (int)d.Length;
            var baseCol = d.Layer switch { 0 => farCol, 2 => nearCol, _ => midCol };
            var alpha = d.Layer switch { 0 => 0.44f, 2 => 0.72f, _ => 0.62f };
            var col = WeatherSprites.Premul(baseCol, alpha);
            var tailCol = WeatherSprites.Premul(baseCol, alpha * 0.45f);

            // Pixel-stepped Bresenham-like vertical streak with exact 3/4 wind slant.
            for (var step = 0; step < len; step++)
            {
                var px = sx - (int)MathF.Round(step * slantSlope);
                var py = sy - step;
                sb.Draw(whitePixel, new Rectangle(px, py, 1, 1), step >= len - 2 ? tailCol : col);
            }
        }
    }

    private void DrawSnow(SpriteBatch sb, Texture2D whitePixel, int icx, int icy, int viewW, int viewH, in WeatherFrame f)
    {
        var farCol = Palette.Named("ice");
        var midCol = Palette.Named("frost");
        var nearCol = Palette.White;
        var shadowCol = WeatherSprites.Premul(Palette.Named("slateblue"), f.SnowCover > 0.25f ? 0.34f : 0.16f);

        for (var i = 0; i < _snowCount; i++)
        {
            ref readonly var s = ref _snow[i];
            var parallax = s.Layer switch { 0 => 0.80f, 2 => 1.22f, _ => 1.0f };
            var flutter = MathF.Sin(s.Phase) * (s.Layer == 0 ? 1.8f : 3.6f);
            var sx = (int)MathF.Floor(s.X + flutter - icx * parallax);
            var sy = (int)MathF.Floor(s.Y - icy * parallax);
            if (sx < -4 || sx > viewW + 4 || sy < -4 || sy > viewH + 4)
                continue;

            var col = s.Layer switch
            {
                0 => WeatherSprites.Premul(farCol, 0.68f),
                2 => WeatherSprites.Premul(nearCol, 0.96f),
                _ => WeatherSprites.Premul(midCol, 0.88f)
            };

            if (s.Size >= 2)
            {
                // Subtle cool-blue underside rim so bright white flakes read cleanly even over snow-covered streets.
                sb.Draw(whitePixel, new Rectangle(sx + 1, sy + 1, 2, 2), shadowCol);
                sb.Draw(whitePixel, new Rectangle(sx, sy, 2, 2), col);
                sb.Draw(whitePixel, new Rectangle(sx, sy, 1, 1), Palette.White);
            }
            else
            {
                if (f.SnowCover > 0.25f && s.Layer >= 1)
                    sb.Draw(whitePixel, new Rectangle(sx + 1, sy + 1, 1, 1), shadowCol);
                sb.Draw(whitePixel, new Rectangle(sx, sy, 1, 1), col);
            }
        }
    }

    private void DrawFogLayer(
        SpriteBatch sb,
        Texture2D tile,
        int icx,
        int icy,
        int viewW,
        int viewH,
        float driftX,
        float parallax,
        float yAmp,
        float alpha,
        float daylight)
    {
        var a = Math.Clamp(alpha, 0f, 0.7f);
        if (a <= 0.01f)
            return;
        var tintBase = daylight < 0.35f ? Palette.Named("coolgrey") : Color.White;
        var tint = tintBase * a;
        var ox = Mod((int)MathF.Floor(icx * parallax - driftX), tile.Width);
        var bob = (int)MathF.Round(MathF.Sin(_time * 0.35f + parallax * 2f) * yAmp);
        var oy = Mod((int)MathF.Floor(icy * parallax) + bob, tile.Height);

        for (var y = -oy; y < viewH; y += tile.Height)
        for (var x = -ox; x < viewW; x += tile.Width)
            sb.Draw(tile, new Vector2(x, y), tint);
    }

    private void DrawLightningBolt(SpriteBatch sb, Texture2D whitePixel, int viewW, int viewH, float flash)
    {
        var rng = new WeatherRng(_boltSeed ^ 0x7f4a7c15);
        var x = rng.Range(viewW * 0.14f, viewW * 0.86f);
        var y = 0f;
        var endY = Math.Max(28f, viewH * rng.Range(0.75f, 0.96f));
        var core = WeatherSprites.Premul(Palette.White, Math.Clamp(flash * 0.95f, 0f, 1f));
        var halo = WeatherSprites.Premul(Palette.Named("ice"), Math.Clamp(flash * 0.45f, 0f, 0.5f));

        while (y < endY)
        {
            var segLen = rng.Range(5f, 11f);
            var dx = rng.Range(-5f, 5f);
            var steps = Math.Max(3, (int)segLen);
            for (var s = 0; s < steps; s++)
            {
                var px = (int)MathF.Round(x + dx * (s / (float)steps));
                var py = (int)MathF.Round(y + segLen * (s / (float)steps));
                sb.Draw(whitePixel, new Rectangle(px - 1, py, 3, 1), halo);
                sb.Draw(whitePixel, new Rectangle(px, py, 1, 1), core);
            }

            // Occasional short fork.
            if (rng.NextFloat() < 0.35f && y > 10f)
            {
                var fx = x;
                var fy = y;
                var fdir = rng.NextFloat() < 0.5f ? -1f : 1f;
                for (var fs = 0; fs < 8; fs++)
                {
                    fx += fdir * 0.8f;
                    fy += 1.4f;
                    sb.Draw(whitePixel, new Rectangle((int)fx, (int)fy, 1, 1), halo);
                }
            }

            x += dx;
            y += segLen;
        }
    }

    // ------------------------------------------------------------------ Particle simulation

    private void UpdateRain(float dt, float icx, float icy, int viewW, int viewH, in WeatherFrame f)
    {
        var target = TargetRainCount(f.Rain);
        while (_rainCount < target && _rainCount < MaxRain)
            SpawnRaindrop(icx, icy, viewW, viewH, f, randomY: false);
        if (_rainCount > target)
            _rainCount = target;

        var slantVx = f.WindX * 140f;
        var windVy = MathF.Max(0f, f.WindY) * 28f;

        for (var i = _rainCount - 1; i >= 0; i--)
        {
            ref var d = ref _rain[i];
            var parallax = d.Layer switch { 0 => 0.82f, 2 => 1.18f, _ => 1.0f };
            d.X += slantVx * parallax * dt;
            d.Y += (d.Speed + windVy) * dt;

            var bottom = icy * parallax + viewH + 14f;
            var hitGround = d.Layer == 1 && d.Y >= d.TargetY;
            if (hitGround || d.Y > bottom)
            {
                if (hitGround && _splashCount < MaxSplashes && _rng.NextFloat() < 0.62f)
                    SpawnGroundSplash(d.X, d.TargetY, f.Puddles, randomAge: false);
                RespawnRaindrop(ref d, icx, icy, viewW, viewH, f, randomY: false);
            }
            else
            {
                // Wrap horizontally so strong gusts keep full screen coverage.
                var minX = icx * parallax - 28f;
                var maxX = icx * parallax + viewW + 28f;
                if (d.X < minX) d.X += viewW + 56f;
                else if (d.X > maxX) d.X -= viewW + 56f;
            }
        }
    }

    private void UpdateSnow(float dt, float icx, float icy, int viewW, int viewH, in WeatherFrame f)
    {
        var target = TargetSnowCount(f.Snow);
        while (_snowCount < target && _snowCount < MaxSnow)
            SpawnSnowflake(icx, icy, viewW, viewH, randomY: false);
        if (_snowCount > target)
            _snowCount = target;

        var driftVx = f.WindX * 42f;
        var driftVy = f.WindY * 8f;

        for (var i = 0; i < _snowCount; i++)
        {
            ref var s = ref _snow[i];
            var parallax = s.Layer switch { 0 => 0.80f, 2 => 1.22f, _ => 1.0f };
            s.Phase += dt * (1.8f + s.Layer * 0.6f);
            s.X += driftVx * parallax * dt;
            s.Y += (s.Speed + driftVy) * dt;

            var minX = icx * parallax - 12f;
            var maxX = icx * parallax + viewW + 12f;
            var maxY = icy * parallax + viewH + 8f;
            if (s.Y > maxY)
            {
                s.Y = icy * parallax - _rng.Range(2f, 16f);
                s.X = icx * parallax + _rng.Range(-10f, viewW + 10f);
            }

            if (s.X < minX) s.X += viewW + 24f;
            else if (s.X > maxX) s.X -= viewW + 24f;
        }
    }

    private void UpdateSplashes(float dt, float icx, float icy, int viewW, int viewH, in WeatherFrame f)
    {
        for (var i = _splashCount - 1; i >= 0; i--)
        {
            _splashes[i].Age += dt;
            if (_splashes[i].Age >= _splashes[i].MaxAge)
                _splashes[i] = _splashes[--_splashCount];
        }

        // Extra gentle ripples inside visible puddles during rain so puddles stay lively.
        if (f.Rain > 0.08f && f.Puddles > 0.05f && _puddles.Count > 0)
        {
            _puddleRippleAcc += dt * (4f + f.Rain * 16f);
            while (_puddleRippleAcc >= 1f && _splashCount < MaxSplashes)
            {
                _puddleRippleAcc -= 1f;
                var idx = (int)(_rng.NextUInt() % (uint)_puddles.Count);
                var p = _puddles[idx];
                if (p.X < icx - 16 || p.X > icx + viewW + 16 || p.Y < icy - 12 || p.Y > icy + viewH + 12)
                    continue;
                var stage = PuddleSites.StageFor(in p, f.Puddles);
                if (stage <= 0)
                    continue;
                var rx = 2f + stage * 2f;
                var ry = rx * 0.45f;
                AddSplash(p.X + _rng.Range(-rx, rx), p.Y + _rng.Range(-ry, ry), ripple: true, size: (byte)Math.Min(2, stage), randomAge: false);
            }
        }
    }

    private void SpawnRaindrop(float icx, float icy, int viewW, int viewH, in WeatherFrame f, bool randomY)
    {
        if (_rainCount >= MaxRain)
            return;
        var d = new Raindrop();
        RespawnRaindrop(ref d, icx, icy, viewW, viewH, f, randomY);
        _rain[_rainCount++] = d;
    }

    private void RespawnRaindrop(ref Raindrop d, float icx, float icy, int viewW, int viewH, in WeatherFrame f, bool randomY)
    {
        var roll = _rng.NextFloat();
        byte layer = roll < 0.30f ? (byte)0 : roll < 0.80f ? (byte)1 : (byte)2;
        var parallax = layer switch { 0 => 0.82f, 2 => 1.18f, _ => 1.0f };
        d.Layer = layer;
        d.X = icx * parallax + _rng.Range(-24f, viewW + 24f);
        d.Y = randomY
            ? icy * parallax + _rng.Range(-10f, viewH)
            : icy * parallax - _rng.Range(4f, 48f);
        d.TargetY = layer == 1
            ? MathF.Max(d.Y + 12f, icy + _rng.Range(10f, viewH - 4f))
            : icy * parallax + viewH + 20f;
        var intensity = Math.Clamp(f.Rain, 0.2f, 1f);
        d.Speed = layer switch
        {
            0 => _rng.Range(210f, 260f) * (0.85f + 0.25f * intensity),
            2 => _rng.Range(360f, 430f) * (0.85f + 0.25f * intensity),
            _ => _rng.Range(280f, 345f) * (0.85f + 0.25f * intensity)
        };
        d.Length = layer switch
        {
            0 => (byte)(4 + (int)(intensity * 3f)),
            2 => (byte)(9 + (int)(intensity * 5f)),
            _ => (byte)(6 + (int)(intensity * 4f))
        };
    }

    private void SpawnSnowflake(float icx, float icy, int viewW, int viewH, bool randomY)
    {
        if (_snowCount >= MaxSnow)
            return;
        var roll = _rng.NextFloat();
        byte layer = roll < 0.32f ? (byte)0 : roll < 0.80f ? (byte)1 : (byte)2;
        var parallax = layer switch { 0 => 0.80f, 2 => 1.22f, _ => 1.0f };
        _snow[_snowCount++] = new Snowflake
        {
            Layer = layer,
            X = icx * parallax + _rng.Range(-8f, viewW + 8f),
            Y = randomY ? icy * parallax + _rng.Range(0f, viewH) : icy * parallax - _rng.Range(2f, 24f),
            Phase = _rng.Range(0f, MathF.Tau),
            Speed = layer switch
            {
                0 => _rng.Range(14f, 22f),
                2 => _rng.Range(32f, 46f),
                _ => _rng.Range(22f, 34f)
            },
            Size = (layer == 2 || (layer == 1 && _rng.NextFloat() < 0.38f)) ? (byte)2 : (byte)1
        };
    }

    private void SpawnGroundSplash(float wx, float wy, float puddles, bool randomAge)
    {
        var ts = _map.TileSize;
        var tx = (int)MathF.Floor(wx / ts);
        var ty = (int)MathF.Floor(wy / ts);
        var surf = SurfaceAt(tx, ty);
        if (surf == WeatherSurface.None)
            return;

        var isRipple = surf == WeatherSurface.Water;
        if (!isRipple && puddles > 0.1f)
        {
            foreach (var p in _puddles)
            {
                if (MathF.Abs(p.X - wx) < 12f && MathF.Abs(p.Y - wy) < 7f && PuddleSites.StageFor(in p, puddles) > 0)
                {
                    isRipple = true;
                    break;
                }
            }
        }

        AddSplash(wx, wy, isRipple, size: isRipple ? (byte)2 : (byte)1, randomAge);
    }

    private void AddSplash(float x, float y, bool ripple, byte size, bool randomAge)
    {
        if (_splashCount >= MaxSplashes)
            return;
        var maxAge = ripple ? _rng.Range(0.32f, 0.52f) : _rng.Range(0.14f, 0.24f);
        _splashes[_splashCount++] = new Splash
        {
            X = x,
            Y = y,
            Age = randomAge ? _rng.Range(0f, maxAge * 0.85f) : 0f,
            MaxAge = maxAge,
            Ripple = ripple,
            Size = size
        };
    }

    private static int TargetRainCount(float rain) =>
        rain <= 0.01f ? 0 : Math.Clamp((int)MathF.Round(30f + rain * (MaxRain - 30f)), 0, MaxRain);

    private static int TargetSnowCount(float snow) =>
        snow <= 0.01f ? 0 : Math.Clamp((int)MathF.Round(24f + snow * (MaxSnow - 24f)), 0, MaxSnow);

    private static float ValueNoise(float x, float y, int seed)
    {
        var x0 = (int)MathF.Floor(x);
        var y0 = (int)MathF.Floor(y);
        var tx = x - x0;
        var ty = y - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        var a = PuddleSites.Unit(PuddleSites.Hash(x0, y0, seed));
        var b = PuddleSites.Unit(PuddleSites.Hash(x0 + 1, y0, seed));
        var c = PuddleSites.Unit(PuddleSites.Hash(x0, y0 + 1, seed));
        var d = PuddleSites.Unit(PuddleSites.Hash(x0 + 1, y0 + 1, seed));
        return (a + (b - a) * tx) + ((c + (d - c) * tx) - (a + (b - a) * tx)) * ty;
    }

    private static int Mod(int a, int m)
    {
        var r = a % m;
        return r < 0 ? r + m : r;
    }

    public void Dispose()
    {
        _snowTex?.Dispose();
        _snowTex = null;
    }
}
