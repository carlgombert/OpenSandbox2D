using OpenSandbox2D.Core;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Title backdrop: the station at dusk with the 6:40 waiting at the platform. Layers from
/// tools/artgen/title.py; this class only animates them (parallax, clouds, stars, smoke, lamps,
/// a blinking DELAYED, the odd crow). Menus are drawn on top by the front end.
/// </summary>
public sealed class TitleScene : IScene
{
    private readonly SpriteFactory _sprites;
    private readonly LightTextureCache _lights;
    private readonly TitleSceneData _data;
    private readonly Random _rng = new(640);
    private readonly List<Puff> _puffs = new();
    private readonly float[] _smokeTimers;
    private readonly (int X, int Y, float Phase, float Speed, Color C)[] _stars;
    private float _time;
    private float _parallaxX;
    private float _crowX = -40f, _crowY = 60f, _crowWait = 6f;
    private float _flicker = 1f;
    private float _intro = 1f;

    public string Name => "Title";

    /// <summary>Pointer in virtual pixels (or null when outside the window); nudges the parallax.</summary>
    public Vector2? Pointer { get; set; }

    public TitleScene(SpriteFactory sprites, LightTextureCache lights, TitleSceneData data)
    {
        _sprites = sprites;
        _lights = lights;
        _data = data;
        _smokeTimers = new float[data.Smoke.Count];
        var starColors = new[] { Palette.Named("white"), Palette.Named("frost"), Palette.Named("moon"), Palette.Named("ice") };
        _stars = Enumerable.Range(0, 80).Select(_ =>
        {
            var y = (int)(Math.Pow(_rng.NextDouble(), 1.6) * 120);
            return (_rng.Next(0, Game1.VirtualWidth), y, (float)(_rng.NextDouble() * MathF.Tau),
                0.6f + (float)_rng.NextDouble() * 2.2f, starColors[_rng.Next(starColors.Length)]);
        }).ToArray();
        // let the smoke columns exist before the first frame
        for (var i = 0; i < 360; i++)
            Step(1f / 30f);
    }

    public void Enter() { }

    public void Exit() { }

    /// <summary>Drops the fade-in from black (harness screenshots).</summary>
    public void SkipIntro() => _intro = 0f;

    public void Update(GameTime gameTime, in FrameInput input)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _intro = Math.Max(0f, _intro - dt / 1.2f);
        Step(dt);
    }

    private void Step(float dt)
    {
        _time += dt;
        var target = Pointer is { } ptr ? (ptr.X - Game1.VirtualWidth / 2f) / (Game1.VirtualWidth / 2f) : 0f;
        _parallaxX += (target - _parallaxX) * Math.Min(1f, dt * 2f);

        for (var i = 0; i < _data.Smoke.Count; i++)
        {
            var s = _data.Smoke[i];
            _smokeTimers[i] -= dt;
            if (_smokeTimers[i] > 0f)
                continue;
            _smokeTimers[i] = 1f / Math.Max(0.05f, s.Rate) * (0.7f + (float)_rng.NextDouble() * 0.6f);
            _puffs.Add(new Puff
            {
                Source = i,
                X = s.X + (float)(_rng.NextDouble() - 0.5) * 2f,
                Y = s.Y,
                Vx = s.Drift * (0.5f + (float)_rng.NextDouble() * 0.5f),
                Vy = -7f - (float)_rng.NextDouble() * 5f,
                Life = 5.5f + (float)_rng.NextDouble() * 2f,
                Size = s.Size
            });
        }

        for (var i = _puffs.Count - 1; i >= 0; i--)
        {
            var p = _puffs[i];
            p.Age += dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Vy *= 1f - dt * 0.25f;                   // rises, then spreads in the wind
            p.Vx += dt * 2.5f;
            if (p.Age >= p.Life)
                _puffs.RemoveAt(i);
        }

        // a crow crosses now and then
        if (_crowWait > 0f)
        {
            _crowWait -= dt;
            if (_crowWait <= 0f)
            {
                _crowX = Game1.VirtualWidth + 10f;
                _crowY = 70f + (float)_rng.NextDouble() * 60f;
            }
        }
        else
        {
            _crowX -= dt * 26f;
            _crowY += MathF.Sin(_time * 1.7f) * dt * 3f;
            if (_crowX < -20f)
                _crowWait = 12f + (float)_rng.NextDouble() * 14f;
        }

        // the platform lamp is old
        _flicker = _rng.NextDouble() < 0.01 ? 0.35f : Math.Min(1f, _flicker + dt * 3f);
    }

    public void Draw(SpriteBatch sb)
    {
        var layers = _data.Layers;
        var farX = layers.FarX + (int)MathF.Round(-_parallaxX * 6f + MathF.Sin(_time * 0.07f) * 3f);
        var stX = (int)MathF.Round(-_parallaxX * 2f);

        Sprite(sb, "title_sky", 0, 0);
        foreach (var (x, y, phase, speed, c) in _stars)
        {
            var a = 0.35f + 0.65f * (0.5f + 0.5f * MathF.Sin(_time * speed + phase));
            sb.Draw(_sprites.WhitePixel, new Rectangle(x, y, 1, 1), c * a);
        }

        Cloud(sb, "title_cloud_b", 70, 3.0f, 40f);
        Cloud(sb, "title_cloud_a", 118, 5.0f, 260f);

        Sprite(sb, "title_far", farX, layers.FarY);
        Blinks(sb, "far", farX - layers.FarX);
        Smoke(sb, "far", farX - layers.FarX);
        Crow(sb);

        Sprite(sb, "title_station", stX, layers.StationY);
        Smoke(sb, "station", stX);
        Glows(sb, stX);
        Blinks(sb, "station", stX);

        if (_sprites.TryGet("title_logo", out var logo))
        {
            var sway = MathF.Sin(_time * 0.9f) > 0.6f ? 1 : 0;
            sb.Draw(logo, new Rectangle((Game1.VirtualWidth - logo.Width) / 2, sway, logo.Width, logo.Height), Color.White);
        }

        // fade in from black on arrival
        if (_intro > 0f)
            sb.Draw(_sprites.WhitePixel, new Rectangle(0, 0, Game1.VirtualWidth, Game1.VirtualHeight), Palette.Black * _intro);
    }

    private void Sprite(SpriteBatch sb, string id, int x, int y)
    {
        if (_sprites.TryGet(id, out var tex))
            sb.Draw(tex, new Vector2(x, y), Color.White);
    }

    private void Cloud(SpriteBatch sb, string id, int y, float speed, float start)
    {
        if (!_sprites.TryGet(id, out var tex))
            return;
        var span = Game1.VirtualWidth + tex.Width;
        var x = (int)((start + _time * speed) % span) - tex.Width;
        sb.Draw(tex, new Vector2(x, y), Color.White);
    }

    private void Blinks(SpriteBatch sb, string layer, int dx)
    {
        foreach (var b in _data.Blink)
        {
            if (b.Layer != layer)
                continue;
            var phase = _time % b.Period / b.Period;
            if (phase >= b.Duty)
                continue;
            var fill = Palette.Named(b.Color);
            var stripe = b.Stripe is { } st ? Palette.Named(st) : fill;
            for (var row = 0; row < b.H; row++)
                sb.Draw(_sprites.WhitePixel, new Rectangle(b.X + dx, b.Y + row, b.W, 1),
                    (row + b.StripePhase) % 2 == 0 && b.Stripe != null ? stripe : fill);
        }
    }

    private void Glows(SpriteBatch sb, int dx)
    {
        foreach (var g in _data.Glows)
        {
            var tex = _lights.Get(g.R);
            var a = 0.24f + g.Pulse * MathF.Sin(_time * 2.3f + g.X);
            if (g.Flicker)
                a *= _flicker;
            var c = Palette.Named(g.Color) * a;
            var x = (int)g.X + dx;
            var y = (int)g.Y;
            if (g.Beam != 0)
            {
                var len = g.R * 5;
                var rect = g.Beam < 0
                    ? new Rectangle(x - len, y - g.R / 2, len + g.R, g.R)
                    : new Rectangle(x - g.R, y - g.R / 2, len + g.R, g.R);
                sb.Draw(tex, rect, c * 0.8f);
            }

            sb.Draw(tex, new Rectangle(x - g.R, y - g.R, g.R * 2 + 1, g.R * 2 + 1), c);
        }
    }

    private void Smoke(SpriteBatch sb, string layer, int dx)
    {
        var warm = Palette.Named("mauve");
        var cool = Palette.Named("lavender");
        var highlight = Palette.Named("frost");
        foreach (var p in _puffs)
        {
            if (_data.Smoke[p.Source].Layer != layer)
                continue;
            var t = p.Age / p.Life;
            var r = Math.Max(1, (int)(p.Size * (1f + t * 2.2f)));
            var a = (t < 0.08f ? t / 0.08f : 1f - t) * 0.32f;
            var body = t < 0.5f ? cool : warm;
            var cx = (int)p.X + dx;
            var cy = (int)p.Y;
            Disc(sb, cx, cy, r, body * a);
            if (r > 3 && t < 0.6f)
                Disc(sb, cx - 1, cy - r / 2, r / 2, highlight * (a * 0.25f));
        }
    }

    /// <summary>A solid pixel disc, one span per row: chunky smoke instead of a soft blob.</summary>
    private void Disc(SpriteBatch sb, int cx, int cy, int r, Color c)
    {
        for (var dy = -r; dy <= r; dy++)
        {
            var w = (int)MathF.Round(MathF.Sqrt(r * r - dy * dy + 0.5f));
            sb.Draw(_sprites.WhitePixel, new Rectangle(cx - w, cy + dy, w * 2 + 1, 1), c);
        }
    }

    private void Crow(SpriteBatch sb)
    {
        if (_crowWait > 0f)
            return;
        var x = (int)_crowX;
        var y = (int)_crowY;
        var up = MathF.Sin(_time * 9f) > 0f;
        var c = Palette.Named("void");
        var px = _sprites.WhitePixel;
        sb.Draw(px, new Rectangle(x, y, 2, 1), c);
        sb.Draw(px, new Rectangle(x - 2, up ? y - 1 : y + 1, 2, 1), c);
        sb.Draw(px, new Rectangle(x + 2, up ? y - 1 : y + 1, 2, 1), c);
        sb.Draw(px, new Rectangle(up ? x - 3 : x - 3, up ? y - 2 : y + 1, 1, 1), c);
        sb.Draw(px, new Rectangle(x + 4, up ? y - 2 : y + 1, 1, 1), c);
    }

    private sealed class Puff
    {
        public int Source;
        public float X, Y, Vx, Vy, Age, Life, Size;
    }
}
