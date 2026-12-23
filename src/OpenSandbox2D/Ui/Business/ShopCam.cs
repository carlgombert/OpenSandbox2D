using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Business;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Ui.Business;

/// <summary>
/// The security-camera view of the shop floor in the owner's software. Customers come in at the rate the star
/// rating and the time of day give, queue at the counter and leave with a bag. While the owner watches, small
/// moments pop up (a full tip jar, a regular waving); clicking one claims it. Nothing here costs anything if
/// ignored.
/// </summary>
public sealed class ShopCam
{
    private const int FigureScale = 2;
    private const int FloorY = 92;
    private const int CounterX = 140;
    private static readonly string[] Coats = { "navy", "oxblood", "olive", "umber", "slate", "wine", "storm", "sepia", "mossdark", "denim", "khaki" };

    private enum Walk { In, Queue, Out }

    private sealed class Shopper
    {
        public float X;
        public Walk State;
        public float Wait;
        public int Look;
        public int Spot;
    }

    private sealed class LiveMoment
    {
        public required BusinessMomentDef Def;
        public Shopper? Who;
        public float Life;
    }

    private readonly List<Shopper> _shoppers = new();
    private readonly Random _rng = new();
    private LiveMoment? _moment;
    private float _spawn = 0.5f;
    private float _nextMoment = 6f;
    private float _time;
    private string? _ticker;

    /// <summary>The moment on screen right now, if any.</summary>
    public BusinessMomentDef? CurrentMoment => _moment?.Def;
    public float MomentLife => _moment?.Life ?? 0f;

    public void Reset(string ticker)
    {
        if (_ticker == ticker)
            return;
        _ticker = ticker;
        _shoppers.Clear();
        _moment = null;
        _spawn = 0.3f;
        _nextMoment = 5f + (float)_rng.NextDouble() * 4f;
        // Start with a few people already in, so the shop never opens empty.
        for (var i = 0; i < 3; i++)
            _shoppers.Add(new Shopper { X = 30 + i * 30, State = Walk.In, Look = _rng.Next(1000) });
    }

    public void Update(float dt, int stars, float hour, IReadOnlyList<BusinessMomentDef> moments, bool momentsLeft)
    {
        _time += dt;

        // Real seconds between customers, from the in-game hourly rate.
        var perHour = BusinessStars.CustomersPerHour(stars, hour);
        _spawn -= dt;
        if (_spawn <= 0f)
        {
            _spawn = Math.Clamp(22f / (float)Math.Max(0.5, perHour), 0.9f, 9f) * (0.7f + (float)_rng.NextDouble() * 0.6f);
            if (_shoppers.Count < 7)
                _shoppers.Add(new Shopper { X = -8, State = Walk.In, Look = _rng.Next(1000) });
        }

        var queue = 0;
        foreach (var s in _shoppers.OrderByDescending(s => s.X))
        {
            switch (s.State)
            {
                case Walk.In:
                    s.Spot = queue;
                    var target = CounterX - 10 - queue * 16;
                    s.X = Math.Min(target, s.X + dt * 26f);
                    if (s.X >= target - 0.5f)
                    {
                        s.State = Walk.Queue;
                        s.Wait = 1.5f + (float)_rng.NextDouble() * 2.5f;
                    }
                    queue++;
                    break;
                case Walk.Queue:
                    s.Spot = queue;
                    var spot = CounterX - 10 - queue * 16;
                    if (s.X < spot)
                        s.X = Math.Min(spot, s.X + dt * 26f);
                    if (queue == 0)
                        s.Wait -= dt;
                    if (s.Wait <= 0f)
                        s.State = Walk.Out;
                    else
                        queue++;
                    break;
                case Walk.Out:
                    s.X -= dt * 30f;
                    break;
            }
        }
        _shoppers.RemoveAll(s => s.State == Walk.Out && s.X < -12);

        if (_moment is { } m)
        {
            m.Life -= dt;
            if (m.Life <= 0f || (m.Who is not null && !_shoppers.Contains(m.Who)))
                _moment = null;
        }
        else if (momentsLeft && moments.Count > 0)
        {
            _nextMoment -= dt;
            if (_nextMoment <= 0f)
            {
                _nextMoment = 9f + (float)_rng.NextDouble() * 10f;
                var who = _shoppers.Where(s => s.State == Walk.Queue).OrderBy(_ => _rng.Next()).FirstOrDefault();
                _moment = new LiveMoment { Def = moments[_rng.Next(moments.Count)], Who = who, Life = 8f };
            }
        }
    }

    /// <summary>Where the moment's marker floats (virtual pixels), for drawing and clicks.</summary>
    public Rectangle MomentRect(Rectangle inner)
    {
        if (_moment is null)
            return Rectangle.Empty;
        var x = _moment.Who is { } w ? inner.X + (int)w.X : inner.X + CounterX + 20;
        return new Rectangle(x - 7, inner.Y + 18, 14, 16);
    }

    /// <summary>Claims the moment if the click lands on it (or on its caption). Returns its id.</summary>
    public string? TryClaim(Point p, Rectangle inner, Rectangle caption)
    {
        if (_moment is null)
            return null;
        if (!MomentRect(inner).Contains(p) && !caption.Contains(p))
            return null;
        var id = _moment.Def.Id;
        _moment = null;
        return id;
    }

    public void DrawPixels(SpriteBatch sb, UiPainter p, Rectangle frame, Rectangle inner, BusinessCompanyDef? company, int projects, string staffCoat)
    {
        var primary = Palette.Named(company?.Brand.Primary ?? "navy");
        var accent = Palette.Named(company?.Brand.Accent ?? "brass");

        // Monitor housing.
        p.Rect(sb, frame, Palette.Named("graphite"));
        p.Rect(sb, frame.X, frame.Y, frame.Width, 1, Palette.Named("gunsmoke"));
        p.Rect(sb, frame.X, frame.Bottom - 1, frame.Width, 1, Palette.Named("soot"));
        p.Rect(sb, frame.Right - 12, frame.Bottom - 8, 3, 3, Palette.Named("signalgreen"));

        // The shop: wall, shelves, counter, floor.
        p.Rect(sb, inner, Color.Lerp(primary, Palette.Black, 0.3f));
        p.Rect(sb, inner.X, inner.Y + 54, inner.Width, 3, accent);
        p.Rect(sb, inner.X, inner.Y + 62, inner.Width, inner.Height - 62, Palette.Named("concrete"));
        for (var x = 0; x < inner.Width; x += 12)
        for (var y = 62; y < inner.Height; y += 6)
        {
            if (((x / 12) + (y / 6)) % 2 == 0)
                p.Rect(sb, inner.X + x, inner.Y + y, 12, 6, Palette.Named("cement"));
        }

        // Door on the left.
        p.Rect(sb, inner.X, inner.Y + 22, 12, 40, Palette.Named("soot"));
        p.Rect(sb, inner.X + 12, inner.Y + 20, 2, 42, Palette.Named("woodmid"));

        // Shelves with the products.
        for (var row = 0; row < 2; row++)
        {
            var sy = inner.Y + 22 + row * 18;
            p.Rect(sb, inner.X + 28, sy + 16, 90, 2, Palette.Named("woodmid"));
            if (company is not null)
            {
                for (var i = 0; i < company.Products.Count; i++)
                    ProductIcons.Draw(sb, p, company.Products[i].Icon, new Rectangle(inner.X + 30 + i * 28 + row * 6, sy, 16, 16));
            }
        }

        // One fixture on the wall for every project built: plants and lamps make the place.
        for (var i = 0; i < Math.Min(projects, 4); i++)
        {
            var fx = inner.X + 64 + i * 28;
            if (i % 2 == 0)
            {
                p.Rect(sb, fx, inner.Y + 4, 10, 2, Palette.Named("lamplight"));
                p.Rect(sb, fx + 4, inner.Y, 2, 4, Palette.Named("iron"));
                p.Rect(sb, fx - 2, inner.Y + 6, 14, 6, Palette.Named("lamplight") * 0.15f);
            }
            else
            {
                p.Rect(sb, fx + 2, inner.Y + 56, 6, 6, Palette.Named("terracotta"));
                p.Rect(sb, fx, inner.Y + 48, 10, 8, Palette.Named("leaf"));
                p.Rect(sb, fx + 2, inner.Y + 45, 6, 4, Palette.Named("leafbright"));
            }
        }

        // Staff behind the counter, then the counter in front of them.
        Figure(sb, p, inner.X + CounterX + 24, inner.Y + 72, 0, staffCoat, apron: true);
        var counter = new Rectangle(inner.X + CounterX + 2, inner.Y + 58, 44, 26);
        p.Rect(sb, counter, accent);
        p.Rect(sb, counter.X, counter.Y, counter.Width, 3, Palette.Named("woodlight"));
        p.Rect(sb, counter.X, counter.Bottom - 2, counter.Width, 2, Color.Lerp(accent, Palette.Black, 0.4f));
        p.Rect(sb, counter.X + 30, counter.Y - 6, 10, 6, Palette.Named("steel"));

        foreach (var s in _shoppers.OrderBy(s => s.X))
            Figure(sb, p, inner.X + (int)s.X, inner.Y + FloorY, s.Look, Coats[s.Look % Coats.Length], bag: s.State == Walk.Out);

        if (_moment is not null)
        {
            var r = MomentRect(inner);
            var bob = (int)MathF.Round(MathF.Sin(_time * 6f) * 2f);
            r.Offset(0, bob);
            p.Rect(sb, r.X + 1, r.Y + 1, r.Width, r.Height, Palette.Black * 0.4f);
            p.Rect(sb, r, Palette.Named("signalyellow"));
            p.Outline(sb, r, Palette.Named("ink"));
            p.Rect(sb, r.Center.X - 1, r.Y + 3, 2, 7, Palette.Named("ink"));
            p.Rect(sb, r.Center.X - 1, r.Y + 12, 2, 2, Palette.Named("ink"));
            p.Rect(sb, r.Center.X - 1, r.Bottom, 3, 3, Palette.Named("signalyellow"));
        }

        // Camera look: scanlines, darker corners, a blinking record light.
        for (var y = inner.Y; y < inner.Bottom; y += 2)
            p.Rect(sb, inner.X, y, inner.Width, 1, Palette.Black * 0.12f);
        p.Rect(sb, inner.X, inner.Y, inner.Width, 3, Palette.Black * 0.25f);
        p.Rect(sb, inner.X, inner.Bottom - 3, inner.Width, 3, Palette.Black * 0.25f);
        if ((int)(_time * 1.5f) % 2 == 0)
            p.Rect(sb, inner.Right - 22, inner.Y + 5, 4, 4, Palette.Named("signalred"));
    }

    private static void Figure(SpriteBatch sb, UiPainter p, int x, int footY, int look, string coat, bool bag = false, bool apron = false)
    {
        const int s = FigureScale;
        var hair = (look / 7 % 4) switch { 0 => "hair", 1 => "hairdark", 2 => "hairgrey", _ => "raven" };
        void R(int rx, int ry, int w, int h, string c) => p.Rect(sb, x + rx * s, footY + ry * s, w * s, h * s, Palette.Named(c));
        R(-2, -3, 2, 3, "soot");
        R(1, -3, 2, 3, "soot");
        R(-3, -11, 7, 8, coat);
        if (apron)
            R(-2, -10, 5, 7, "ivory");
        R(-2, -16, 5, 5, look % 3 == 0 ? "skinmid" : "skin");
        R(-2, -17, 5, 2, hair);
        if (bag)
            R(-5, -8, 3, 4, "biscuit");
    }

    public void DrawText(in UiText t, Rectangle inner, float hour, int day)
    {
        var green = Palette.Named("signalgreen");
        t.Draw("CAM 1 · FLOOR", inner.X + 5, inner.Y + 4, 4.5f, green);
        t.Draw("REC", inner.Right - 16, inner.Y + 4, 4.5f, Palette.Named("signalred"));
        var h = (int)MathF.Floor(hour);
        var m = (int)((hour - h) * 60f);
        t.Draw($"D{day} {h:00}:{m:00}", inner.Right - 5, inner.Bottom - 9, 4.5f, green, TextAlign.Right);
    }
}
