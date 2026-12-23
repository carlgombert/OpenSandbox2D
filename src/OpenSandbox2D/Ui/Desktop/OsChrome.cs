using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Ui.Desktop;

/// <summary>
/// Period early-2000s desktop OS drawing helpers (classic 3D bevels, title bars, icons, sector badges, charts).
/// Every color comes strictly from <see cref="Palette"/>.
/// </summary>
public sealed class OsChrome
{
    private readonly UiPainter _p;

    public Color Wallpaper { get; }
    public Color WallpaperGrid { get; }
    public Color Face { get; }
    public Color FaceHover { get; }
    public Color FacePressed { get; }
    public Color Highlight { get; }
    public Color SoftHighlight { get; }
    public Color Shadow { get; }
    public Color DarkShadow { get; }
    public Color TitleActiveLeft { get; }
    public Color TitleActiveRight { get; }
    public Color TitleInactive { get; }
    public Color FieldBg { get; }
    public Color TerminalBg { get; }
    public Color TerminalGrid { get; }
    public Color InkText { get; }
    public Color MutedText { get; }
    public Color UpColor { get; }
    public Color UpBright { get; }
    public Color UpTint { get; }
    public Color DownColor { get; }
    public Color DownBright { get; }
    public Color DownTint { get; }
    public Color AccentGold { get; }
    public Color AccentHoney { get; }
    public Color AccentCyan { get; }

    public OsChrome(UiPainter painter)
    {
        _p = painter;
        Wallpaper = Palette.Named("teal");
        WallpaperGrid = Palette.Named("seagreen");
        Face = Palette.Named("silver");
        FaceHover = Palette.Named("bleached");
        FacePressed = Palette.Named("fog");
        Highlight = Palette.Named("white");
        SoftHighlight = Palette.Named("paper");
        Shadow = Palette.Named("slate");
        DarkShadow = Palette.Named("coal");
        TitleActiveLeft = Palette.Named("navy");
        TitleActiveRight = Palette.Named("river");
        TitleInactive = Palette.Named("slate");
        FieldBg = Palette.Named("ivory");
        TerminalBg = Palette.Named("coal");
        TerminalGrid = Palette.Named("graphite");
        InkText = Palette.Named("ink");
        MutedText = Palette.Named("slate");
        UpColor = Palette.Named("emerald");
        UpBright = Palette.Named("signalgreen");
        UpTint = Palette.Named("mint");
        DownColor = Palette.Named("crimson");
        DownBright = Palette.Named("signalred");
        DownTint = Palette.Named("coral");
        AccentGold = Palette.Named("gold");
        AccentHoney = Palette.Named("honey");
        AccentCyan = Palette.Named("neoncyan");
    }

    public UiPainter Painter => _p;

    /// <summary>Classic raised 3D bevelled rectangle (windows, taskbar, buttons).</summary>
    public void Raised(SpriteBatch sb, Rectangle r, Color? fill = null)
    {
        if (r.Width <= 0 || r.Height <= 0)
            return;
        _p.Rect(sb, r, fill ?? Face);
        _p.Rect(sb, r.X, r.Y, r.Width - 1, 1, Highlight);
        _p.Rect(sb, r.X, r.Y, 1, r.Height - 1, Highlight);
        _p.Rect(sb, r.X, r.Bottom - 1, r.Width, 1, DarkShadow);
        _p.Rect(sb, r.Right - 1, r.Y, 1, r.Height, DarkShadow);
        if (r.Width >= 4 && r.Height >= 4)
        {
            _p.Rect(sb, r.X + 1, r.Bottom - 2, r.Width - 2, 1, Shadow);
            _p.Rect(sb, r.Right - 2, r.Y + 1, 1, r.Height - 2, Shadow);
        }
    }

    /// <summary>Classic sunken/recessed 3D bevelled rectangle (lists, charts, trays, active taskbar buttons).</summary>
    public void Sunken(SpriteBatch sb, Rectangle r, Color? fill = null)
    {
        if (r.Width <= 0 || r.Height <= 0)
            return;
        _p.Rect(sb, r, fill ?? FieldBg);
        _p.Rect(sb, r.X, r.Y, r.Width - 1, 1, Shadow);
        _p.Rect(sb, r.X, r.Y, 1, r.Height - 1, Shadow);
        _p.Rect(sb, r.X, r.Bottom - 1, r.Width, 1, Highlight);
        _p.Rect(sb, r.Right - 1, r.Y, 1, r.Height, Highlight);
        if (r.Width >= 4 && r.Height >= 4)
        {
            _p.Rect(sb, r.X + 1, r.Y + 1, r.Width - 3, 1, DarkShadow);
            _p.Rect(sb, r.X + 1, r.Y + 1, 1, r.Height - 3, DarkShadow);
        }
    }

    public void Button(SpriteBatch sb, Rectangle r, bool hovered, bool active = false, bool enabled = true, Color? activeFill = null)
    {
        if (!enabled)
        {
            Raised(sb, r, FacePressed);
            return;
        }

        if (active)
        {
            Sunken(sb, r, activeFill ?? SoftHighlight);
            return;
        }

        Raised(sb, r, hovered ? FaceHover : Face);
    }

    /// <summary>Vibrant bevelled action button (green buy, red sell, gold highlight).</summary>
    public void ActionButton(SpriteBatch sb, Rectangle r, Color body, Color topEdge, Color bottomEdge, bool enabled)
    {
        if (!enabled)
        {
            Raised(sb, r, FacePressed);
            return;
        }
        _p.Rect(sb, r, body);
        _p.Rect(sb, r.X, r.Y, r.Width - 1, 1, topEdge);
        _p.Rect(sb, r.X, r.Y, 1, r.Height - 1, topEdge);
        _p.Rect(sb, r.X, r.Bottom - 1, r.Width, 1, DarkShadow);
        _p.Rect(sb, r.Right - 1, r.Y, 1, r.Height, DarkShadow);
        if (r.Width >= 4 && r.Height >= 4)
        {
            _p.Rect(sb, r.X + 1, r.Bottom - 2, r.Width - 2, 1, bottomEdge);
            _p.Rect(sb, r.Right - 2, r.Y + 1, 1, r.Height - 2, bottomEdge);
        }
    }

    public void WindowFrame(SpriteBatch sb, Rectangle bounds, bool active, out Rectangle titleBar, out Rectangle minBtn, out Rectangle closeBtn, out Rectangle client)
    {
        _p.Rect(sb, new Rectangle(bounds.X + 2, bounds.Y + 2, bounds.Width, bounds.Height), Palette.Black * 0.35f);
        Raised(sb, bounds, Face);

        titleBar = new Rectangle(bounds.X + 3, bounds.Y + 3, bounds.Width - 6, 13);
        if (active)
        {
            var split = titleBar.Width * 2 / 3;
            _p.Rect(sb, titleBar.X, titleBar.Y, split, titleBar.Height, TitleActiveLeft);
            _p.Rect(sb, titleBar.X + split, titleBar.Y, titleBar.Width - split, titleBar.Height, TitleActiveRight);
        }
        else
        {
            _p.Rect(sb, titleBar, TitleInactive);
        }

        closeBtn = new Rectangle(titleBar.Right - 11, titleBar.Y + 2, 9, 9);
        minBtn = new Rectangle(closeBtn.X - 11, titleBar.Y + 2, 9, 9);
        client = new Rectangle(bounds.X + 3, titleBar.Bottom + 2, bounds.Width - 6, bounds.Bottom - titleBar.Bottom - 5);
    }

    public void WindowControls(SpriteBatch sb, Rectangle minBtn, bool minHover, Rectangle closeBtn, bool closeHover)
    {
        Raised(sb, minBtn, minHover ? FaceHover : Face);
        _p.Rect(sb, minBtn.X + 2, minBtn.Bottom - 3, 5, 1, DarkShadow);

        Raised(sb, closeBtn, closeHover ? DownBright : Face);
        var xCol = closeHover ? Highlight : DarkShadow;
        for (var i = 0; i < 5; i++)
        {
            _p.Rect(sb, closeBtn.X + 2 + i, closeBtn.Y + 2 + i, 1, 1, xCol);
            _p.Rect(sb, closeBtn.Right - 3 - i, closeBtn.Y + 2 + i, 1, 1, xCol);
        }
    }

    /// <summary>Draws a crisp 7×7 palette pixel-art badge for a regional industry sector.</summary>
    public void DrawSectorIcon(SpriteBatch sb, string sectorId, int x, int y)
    {
        var bg = SectorColor(sectorId);
        _p.Rect(sb, x, y, 7, 7, bg);
        var fg = Highlight;
        switch (sectorId.ToLowerInvariant())
        {
            case "steel": // I-beam / anvil bar
                _p.Rect(sb, x + 1, y + 1, 5, 1, fg);
                _p.Rect(sb, x + 3, y + 2, 1, 3, fg);
                _p.Rect(sb, x + 1, y + 5, 5, 1, fg);
                break;
            case "energy": // lightning bolt
                _p.Rect(sb, x + 4, y + 1, 1, 2, AccentGold);
                _p.Rect(sb, x + 2, y + 3, 3, 1, AccentGold);
                _p.Rect(sb, x + 2, y + 4, 1, 2, AccentGold);
                break;
            case "spirits": // bottle silhouette
                _p.Rect(sb, x + 3, y + 1, 1, 2, fg);
                _p.Rect(sb, x + 2, y + 3, 3, 3, fg);
                break;
            case "agriculture": // grain stalk
                _p.Rect(sb, x + 3, y + 1, 1, 5, AccentHoney);
                _p.Rect(sb, x + 2, y + 2, 1, 1, AccentHoney);
                _p.Rect(sb, x + 4, y + 3, 1, 1, AccentHoney);
                _p.Rect(sb, x + 2, y + 4, 1, 1, AccentHoney);
                break;
            case "textiles": // woven grid
                _p.Rect(sb, x + 1, y + 2, 5, 1, fg);
                _p.Rect(sb, x + 1, y + 4, 5, 1, fg);
                _p.Rect(sb, x + 2, y + 1, 1, 5, fg);
                _p.Rect(sb, x + 4, y + 1, 1, 5, fg);
                break;
            case "logistics": // rail tracks
                _p.Rect(sb, x + 2, y + 1, 1, 5, fg);
                _p.Rect(sb, x + 4, y + 1, 1, 5, fg);
                _p.Rect(sb, x + 1, y + 2, 5, 1, fg);
                _p.Rect(sb, x + 1, y + 4, 5, 1, fg);
                break;
            case "banking": // coin / vault pillar
                _p.Rect(sb, x + 2, y + 1, 3, 1, AccentGold);
                _p.Rect(sb, x + 1, y + 2, 5, 3, AccentGold);
                _p.Rect(sb, x + 2, y + 5, 3, 1, AccentGold);
                _p.Rect(sb, x + 3, y + 2, 1, 3, bg);
                break;
            case "telecom": // signal tower
                _p.Rect(sb, x + 3, y + 2, 1, 4, fg);
                _p.Rect(sb, x + 1, y + 1, 1, 2, AccentCyan);
                _p.Rect(sb, x + 5, y + 1, 1, 2, AccentCyan);
                _p.Rect(sb, x + 2, y + 5, 3, 1, fg);
                break;
            default: // commerce / local shop awning
                _p.Rect(sb, x + 1, y + 1, 5, 2, AccentHoney);
                _p.Rect(sb, x + 2, y + 3, 3, 3, fg);
                break;
        }
    }

    public static Color SectorColor(string sectorId) => sectorId.ToLowerInvariant() switch
    {
        "steel" => Palette.Named("steeldark"),
        "energy" => Palette.Named("amber"),
        "spirits" => Palette.Named("wine"),
        "agriculture" => Palette.Named("moss"),
        "textiles" => Palette.Named("violet"),
        "logistics" => Palette.Named("river"),
        "banking" => Palette.Named("navy"),
        "telecom" => Palette.Named("lagoon"),
        _ => Palette.Named("brick")
    };

    /// <summary>Draws a crisp 16×16 pixel-art desktop icon built from palette colors.</summary>
    public void DrawAppIcon(SpriteBatch sb, string kind, int x, int y)
    {
        switch (kind)
        {
            case "stocks":
                _p.Rect(sb, x + 1, y + 1, 14, 11, DarkShadow);
                _p.Rect(sb, x + 2, y + 2, 12, 9, Palette.Named("bone"));
                _p.Rect(sb, x + 3, y + 3, 10, 7, Palette.Named("coal"));
                _p.Rect(sb, x + 4, y + 7, 2, 2, DownBright);
                _p.Rect(sb, x + 7, y + 5, 2, 4, UpBright);
                _p.Rect(sb, x + 10, y + 4, 2, 5, UpBright);
                _p.Rect(sb, x + 4, y + 6, 3, 1, AccentCyan);
                _p.Rect(sb, x + 7, y + 4, 5, 1, AccentGold);
                _p.Rect(sb, x + 6, y + 12, 4, 2, Palette.Named("putty"));
                _p.Rect(sb, x + 4, y + 14, 8, 1, DarkShadow);
                break;

            case "notes":
                _p.Rect(sb, x + 2, y + 1, 12, 14, DarkShadow);
                _p.Rect(sb, x + 3, y + 2, 10, 12, Palette.Named("ivory"));
                _p.Rect(sb, x + 3, y + 2, 10, 3, Palette.Named("river"));
                _p.Rect(sb, x + 4, y + 6, 8, 1, Shadow);
                _p.Rect(sb, x + 4, y + 8, 7, 1, Shadow);
                _p.Rect(sb, x + 4, y + 10, 8, 1, Shadow);
                _p.Rect(sb, x + 4, y + 12, 5, 1, Shadow);
                break;

            case "business":
                // Crisp mahogany & brass executive briefcase icon
                _p.Rect(sb, x + 5, y + 2, 6, 2, DarkShadow);
                _p.Rect(sb, x + 6, y + 3, 4, 1, AccentGold);
                _p.Rect(sb, x + 1, y + 4, 14, 10, DarkShadow);
                _p.Rect(sb, x + 2, y + 5, 12, 8, Palette.Named("oxblood"));
                _p.Rect(sb, x + 2, y + 5, 12, 3, Palette.Named("rust"));
                _p.Rect(sb, x + 2, y + 8, 12, 1, DarkShadow);
                _p.Rect(sb, x + 7, y + 7, 2, 3, AccentGold);
                break;

            default:
                _p.Rect(sb, x + 2, y + 2, 12, 10, DarkShadow);
                _p.Rect(sb, x + 3, y + 3, 10, 8, Palette.Named("linen"));
                _p.Rect(sb, x + 4, y + 4, 8, 5, Palette.Named("lagoon"));
                _p.Rect(sb, x + 5, y + 12, 6, 2, Palette.Named("putty"));
                break;
        }
    }

    public void DrawStartEmblem(SpriteBatch sb, int x, int y)
    {
        _p.Rect(sb, x, y, 3, 3, DownBright);
        _p.Rect(sb, x + 4, y, 3, 3, UpBright);
        _p.Rect(sb, x, y + 4, 3, 3, TitleActiveRight);
        _p.Rect(sb, x + 4, y + 4, 3, 3, AccentGold);
    }

    /// <summary>Pixel-snapped Bresenham line for crisp price charts in 480×270 virtual space.</summary>
    public void DrawLine(SpriteBatch sb, int x0, int y0, int x1, int y1, Color color)
    {
        var dx = Math.Abs(x1 - x0);
        var sx = x0 < x1 ? 1 : -1;
        var dy = -Math.Abs(y1 - y0);
        var sy = y0 < y1 ? 1 : -1;
        var err = dx + dy;

        while (true)
        {
            _p.Rect(sb, x0, y0, 1, 1, color);
            if (x0 == x1 && y0 == y1)
                break;
            var e2 = 2 * err;
            if (e2 >= dy)
            {
                err += dy;
                x0 += sx;
            }
            if (e2 <= dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    /// <summary>Draws a shaded area column under a line segment from (x0,y0) to (x1,y1) down to baselineY.</summary>
    public void DrawAreaSegment(SpriteBatch sb, int x0, int y0, int x1, int y1, int baselineY, Color fill)
    {
        if (x1 <= x0)
            return;
        var span = x1 - x0;
        for (var x = x0; x <= x1; x++)
        {
            var t = (x - x0) / (float)span;
            var y = (int)MathF.Round(y0 + (y1 - y0) * t);
            var h = baselineY - y;
            if (h > 0)
                _p.Rect(sb, x, y, 1, h, fill);
        }
    }

    /// <summary>Horizontal dashed reference line (e.g. player's average buy price on the chart).</summary>
    public void DrawDashedHLine(SpriteBatch sb, int x0, int x1, int y, Color color, int dash = 3, int gap = 2)
    {
        for (var x = x0; x < x1; x += dash + gap)
            _p.Rect(sb, x, y, Math.Min(dash, x1 - x), 1, color);
    }
}
