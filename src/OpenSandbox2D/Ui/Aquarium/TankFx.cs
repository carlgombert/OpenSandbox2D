using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Aquarium;

/// <summary>
/// Moving water around the animals: light shafts from the surface, drifting specks, bubble
/// streams from the air stones and the rings left by a tap on the glass. Tank pixels.
/// </summary>
public sealed class TankFx
{
    private sealed class Mote
    {
        public float X, Y, Speed, Phase;
        public bool Bright;
    }

    private sealed class Bubble
    {
        public float X, Y, Speed, Phase;
        public int Size;
    }

    private sealed class Ring
    {
        public float X, Y, Age;
    }

    private const float RingLife = 0.7f;
    private readonly List<Mote> _motes = new();
    private readonly List<Bubble> _bubbles = new();
    private readonly List<Ring> _rings = new();
    private readonly float[] _stones;
    private readonly Random _rng;
    private readonly float _w;
    private readonly float _h;
    private readonly TankScene _scene;
    private float _time;
    private float _bubbleTimer;

    public TankFx(TankScene scene, float width, float height, int seed)
    {
        _scene = scene;
        _w = width;
        _h = height;
        _rng = new Random(seed);
        var count = (int)(width * height / 1400f);
        for (var i = 0; i < count; i++)
        {
            _motes.Add(new Mote
            {
                X = (float)_rng.NextDouble() * width,
                Y = (float)_rng.NextDouble() * height,
                Speed = 1.5f + (float)_rng.NextDouble() * 3f,
                Phase = (float)(_rng.NextDouble() * Math.PI * 2),
                Bright = _rng.NextDouble() < 0.3
            });
        }

        _stones = scene switch
        {
            TankScene.Reef => new[] { width * 0.07f, width * 0.93f },
            TankScene.Den => new[] { width * 0.9f },
            _ => Array.Empty<float>()
        };
    }

    public void Tap(float x, float y) => _rings.Add(new Ring { X = x, Y = y });

    public void Update(float dt)
    {
        _time += dt;
        foreach (var m in _motes)
        {
            m.Y += m.Speed * dt;
            m.X += MathF.Sin(_time * 0.4f + m.Phase) * 2f * dt;
            if (m.Y > _h)
            {
                m.Y -= _h;
                m.X = (float)_rng.NextDouble() * _w;
            }
        }

        _bubbleTimer -= dt;
        if (_stones.Length > 0 && _bubbleTimer <= 0f)
        {
            _bubbleTimer = 0.12f + (float)_rng.NextDouble() * 0.2f;
            var sx = _stones[_rng.Next(_stones.Length)];
            _bubbles.Add(new Bubble
            {
                X = sx + (float)(_rng.NextDouble() - 0.5) * 4f,
                Y = _h - 6f,
                Speed = 26f + (float)_rng.NextDouble() * 18f,
                Phase = (float)(_rng.NextDouble() * Math.PI * 2),
                Size = _rng.NextDouble() < 0.25 ? 3 : _rng.NextDouble() < 0.5 ? 2 : 1
            });
        }

        for (var i = _bubbles.Count - 1; i >= 0; i--)
        {
            var b = _bubbles[i];
            b.Y -= b.Speed * dt;
            b.X += MathF.Sin(_time * 5f + b.Phase) * 6f * dt;
            if (b.Y < 1f)
                _bubbles.RemoveAt(i);
        }

        for (var i = _rings.Count - 1; i >= 0; i--)
        {
            _rings[i].Age += dt;
            if (_rings[i].Age >= RingLife)
                _rings.RemoveAt(i);
        }
    }

    /// <summary>Shafts of light from the surface, behind the nearest animals.</summary>
    public void DrawShafts(SpriteBatch sb, Texture2D pixel, Point origin)
    {
        var c = Palette.Named(_scene switch
        {
            TankScene.Den => "mint",
            TankScene.River => "honey",
            TankScene.Jelly => "periwinkle",
            _ => "foam"
        });
        var shafts = _scene switch
        {
            TankScene.OpenOcean => 5,
            TankScene.Reef or TankScene.Sand => 4,
            TankScene.Jelly or TankScene.River => 3,
            _ => 2
        };
        var strength = _scene switch
        {
            TankScene.Sand => 0.16f,
            TankScene.Jelly => 0.07f,
            _ => 0.11f
        };
        for (var i = 0; i < shafts; i++)
        {
            var baseX = _w * (0.1f + i / (float)shafts) + MathF.Sin(_time * 0.11f + i * 2.1f) * 18f;
            var width = 10f + (i * 7) % 13;
            var pulse = 0.55f + 0.45f * MathF.Sin(_time * 0.37f + i * 1.7f);
            var depth = _h * (_scene is TankScene.Den or TankScene.River ? 0.7f : 0.85f);
            for (var y = 0; y < depth; y += 1)
            {
                var k = 1f - y / depth;
                var a = strength * pulse * k * k;
                if (a < 0.01f)
                    break;
                var x = baseX + y * 0.42f;
                var wy = width + y * 0.12f;
                sb.Draw(pixel, new Rectangle(origin.X + (int)x, origin.Y + y, (int)wy, 1), c * a);
            }
        }
    }

    /// <summary>Specks and bubbles, drawn in front of the animals.</summary>
    public void DrawParticles(SpriteBatch sb, Texture2D pixel, Point origin)
    {
        var dim = Palette.Named(_scene switch
        {
            TankScene.OpenOcean => "horizon",
            TankScene.River => "ochre",
            TankScene.Jelly => "periwinkle",
            _ => "seafoam"
        });
        var bright = Palette.Named(_scene == TankScene.River ? "honey" : "ice");
        foreach (var m in _motes)
        {
            var twinkle = 0.35f + 0.25f * MathF.Sin(_time * 1.3f + m.Phase);
            sb.Draw(pixel, new Rectangle(origin.X + (int)m.X, origin.Y + (int)m.Y, 1, 1), (m.Bright ? bright : dim) * twinkle);
        }

        var rim = Palette.Named("frost");
        var shine = Palette.Named("white");
        foreach (var b in _bubbles)
        {
            var x = origin.X + (int)b.X;
            var y = origin.Y + (int)b.Y;
            if (b.Size == 1)
            {
                sb.Draw(pixel, new Rectangle(x, y, 1, 1), rim * 0.8f);
                continue;
            }

            var s = b.Size;
            sb.Draw(pixel, new Rectangle(x + 1, y, s - 1, 1), rim * 0.75f);
            sb.Draw(pixel, new Rectangle(x + 1, y + s, s - 1, 1), rim * 0.5f);
            sb.Draw(pixel, new Rectangle(x, y + 1, 1, s - 1), rim * 0.75f);
            sb.Draw(pixel, new Rectangle(x + s, y + 1, 1, s - 1), rim * 0.5f);
            sb.Draw(pixel, new Rectangle(x + 1, y + 1, 1, 1), shine * 0.9f);
        }

        foreach (var r in _rings)
        {
            var k = r.Age / RingLife;
            var radius = 3f + k * 22f;
            var a = (1f - k) * 0.8f;
            Circle(sb, pixel, origin.X + r.X, origin.Y + r.Y, radius, Palette.Named("frost") * a);
            if (radius > 8f)
                Circle(sb, pixel, origin.X + r.X, origin.Y + r.Y, radius - 6f, Palette.Named("frost") * (a * 0.5f));
        }
    }

    private static void Circle(SpriteBatch sb, Texture2D pixel, float cx, float cy, float r, Color c)
    {
        var steps = Math.Max(12, (int)(r * 4f));
        var lastX = int.MinValue;
        var lastY = int.MinValue;
        for (var i = 0; i < steps; i++)
        {
            var a = i / (float)steps * MathF.PI * 2f;
            var x = (int)MathF.Round(cx + MathF.Cos(a) * r);
            var y = (int)MathF.Round(cy + MathF.Sin(a) * r * 0.8f);
            if (x == lastX && y == lastY)
                continue;
            sb.Draw(pixel, new Rectangle(x, y, 1, 1), c);
            lastX = x;
            lastY = y;
        }
    }
}
