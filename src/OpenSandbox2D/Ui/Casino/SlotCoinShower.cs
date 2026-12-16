using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Casino;

/// <summary>
/// Coins that fountain out of the payout chute on a big win, spin as they fall, bounce and pile
/// up in the coin tray. Deterministic per burst so screenshots are repeatable.
/// </summary>
public sealed class SlotCoinShower
{
    private const float Gravity = 300f;
    private const int MaxCoins = 140;

    private struct Coin
    {
        public float X, Y, Vx, Vy, Spin, SpinRate, Age;
        public bool Resting;
    }

    private readonly List<Coin> _coins = new();
    private Random _rng = new(7);
    private float _emitLeft;
    private float _rate;
    private float _carry;

    public bool Active => _emitLeft > 0f || _coins.Count > 0;

    /// <summary>Spill coins for <paramref name="seconds"/> at <paramref name="perSecond"/>.</summary>
    public void Burst(float seconds, float perSecond, int seed)
    {
        _rng = new Random(seed);
        _emitLeft = seconds;
        _rate = perSecond;
        _carry = 0f;
    }

    public void Clear()
    {
        _coins.Clear();
        _emitLeft = 0f;
    }

    public void Update(float dt)
    {
        if (_emitLeft > 0f)
        {
            _emitLeft -= dt;
            _carry += _rate * dt;
            while (_carry >= 1f && _coins.Count < MaxCoins)
            {
                _carry -= 1f;
                Spawn();
            }
        }

        var floor = SlotCabinetBackdrop.TrayFloor;
        var tray = SlotCabinetBackdrop.Tray;
        for (var i = _coins.Count - 1; i >= 0; i--)
        {
            var c = _coins[i];
            c.Age += dt;
            if (!c.Resting)
            {
                c.Vy += Gravity * dt;
                c.X += c.Vx * dt;
                c.Y += c.Vy * dt;
                c.Spin += c.SpinRate * dt;
                var inTray = c.X > tray.X + 6 && c.X < tray.Right - 6;
                if (inTray && c.Y >= floor && c.Vy > 0f)
                {
                    c.Y = floor;
                    if (c.Vy > 70f)
                    {
                        c.Vy *= -0.32f;
                        c.Vx *= 0.6f;
                    }
                    else
                    {
                        c.Resting = true;
                        c.Spin = 0f;
                    }
                }
            }

            // Coins outside the tray fall off screen; resting coins fade after a while.
            if (c.Y > Game1.VirtualHeight + 10 || (c.Resting && c.Age > 4.5f))
                _coins.RemoveAt(i);
            else
                _coins[i] = c;
        }
    }

    private void Spawn()
    {
        // Spit up out of the payout chute at the back of the tray and rain down across it.
        var tray = SlotCabinetBackdrop.Tray;
        var x = tray.Center.X + (float)(_rng.NextDouble() * 2 - 1) * 12f;
        var targetX = tray.X + 12 + (float)_rng.NextDouble() * (tray.Width - 24);
        var vy = -45f - (float)_rng.NextDouble() * 45f;
        // Time to fall to the tray floor, then the horizontal speed that lands there.
        var y0 = tray.Y + 4f;
        var drop = SlotCabinetBackdrop.TrayFloor - y0;
        var t = (-vy + MathF.Sqrt(vy * vy + 2f * Gravity * drop)) / Gravity;
        _coins.Add(new Coin
        {
            X = x,
            Y = y0,
            Vx = (targetX - x) / t,
            Vy = vy,
            Spin = (float)_rng.NextDouble() * MathF.Tau,
            SpinRate = 8f + (float)_rng.NextDouble() * 10f
        });
    }

    public void Draw(SpriteBatch sb, CasinoPainter paint)
    {
        var face = paint.Sprites.Get("casino_coin");
        var edge = paint.Sprites.Get("casino_coin_edge");
        foreach (var c in _coins)
        {
            var alpha = c.Resting ? Math.Clamp((4.5f - c.Age) / 0.6f, 0f, 1f) : 1f;
            var x = (int)MathF.Round(c.X) - 4;
            var y = (int)MathF.Round(c.Y) - 4;
            if (c.Resting)
            {
                // Lying flat in the tray: a squashed disc.
                sb.Draw(face, new Rectangle(x, y + 3, 9, 4), Color.White * alpha);
                continue;
            }

            var w = MathF.Abs(MathF.Cos(c.Spin));
            if (w < 0.3f)
            {
                sb.Draw(edge, new Vector2(x, y), Color.White * alpha);
                continue;
            }

            var dw = Math.Max(3, (int)MathF.Round(9 * w));
            sb.Draw(face, new Rectangle(x + (9 - dw) / 2, y, dw, 9), Color.White * alpha);
        }
    }
}
