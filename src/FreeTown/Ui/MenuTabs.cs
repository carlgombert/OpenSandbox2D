using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Ui;

/// <summary>
/// Folder tabs sitting on top of the player menu window (Bag · Journal · Map). The active tab
/// runs into the window's red header strip; the others sit behind it, darker.
/// </summary>
public sealed class MenuTabs
{
    public static readonly Rectangle Window = new(40, 26, 400, 216);
    private const int TabY = 13;
    private const int TabH = 16;

    private static readonly (MenuTab Tab, string Label, string Key)[] Tabs =
    {
        (MenuTab.Bag, "Bag", "I"),
        (MenuTab.Journal, "Journal", "J"),
        (MenuTab.Map, "Map", "M")
    };

    private readonly UiPainter _paint;
    private readonly Rectangle[] _rects = new Rectangle[Tabs.Length];
    private int _hover = -1;

    public MenuTabs(UiPainter paint, UiText measure)
    {
        _paint = paint;
        var x = Window.X + 10;
        for (var i = 0; i < Tabs.Length; i++)
        {
            var w = (int)MathF.Ceiling(measure.Measure(Tabs[i].Label, HudLayout.Body)) + 26;
            _rects[i] = new Rectangle(x, TabY, w, TabH);
            x += w + 2;
        }
    }

    /// <summary>Hover and click; returns the tab clicked, if any.</summary>
    public MenuTab? Update(UiInput ui)
    {
        _hover = -1;
        for (var i = 0; i < _rects.Length; i++)
        {
            if (!ui.Over(_rects[i]))
                continue;
            _hover = i;
            if (ui.Click)
                return Tabs[i].Tab;
        }

        return null;
    }

    public bool Over(UiInput ui) => _rects.Any(ui.Over);

    public static MenuTab Next(MenuTab tab) => (MenuTab)(((int)tab + 1) % Tabs.Length);

    public void DrawPixels(SpriteBatch sb, MenuTab active)
    {
        for (var i = 0; i < Tabs.Length; i++)
        {
            var r = _rects[i];
            var on = Tabs[i].Tab == active;
            var top = on ? r.Y : r.Y + 2;
            var bottom = on ? Window.Y + 4 : Window.Y + 1;
            var body = new Rectangle(r.X, top, r.Width, bottom - top);
            // Rim, brass bevel, fill. The active tab is the header's maroon and covers the window frame.
            _paint.Rect(sb, body.X + 1, body.Y, body.Width - 2, body.Height, Palette.Named("coal"));
            _paint.Rect(sb, body.X, body.Y + 1, body.Width, body.Height - 1, Palette.Named("coal"));
            var bevel = UiPainter.Inset(body, 1);
            _paint.Rect(sb, bevel.X, bevel.Y, bevel.Width, bevel.Height + 1, Palette.Named("brassdark"));
            _paint.Rect(sb, bevel.X, bevel.Y, bevel.Width - 1, 1, on ? Palette.Gold : Palette.Named("brass"));
            var fill = new Rectangle(bevel.X + 1, bevel.Y + 1, bevel.Width - 2, bevel.Height + (on ? 2 : -1));
            var hovered = i == _hover && !on;
            _paint.Rect(sb, fill, Palette.Named(on ? "maroon" : hovered ? "gunmetal" : "graphite"));
            _paint.Rect(sb, fill.X, fill.Y, fill.Width, 1, Palette.Named(on ? "crimson" : hovered ? "gunsmoke" : "gunmetal"));
            // key letter cap
            var cap = new Rectangle(fill.Right - 10, fill.Y + 2, 8, 8);
            _paint.Rect(sb, cap, Palette.Named(on ? "oxblood" : "soot"));
            _paint.Rect(sb, cap.X, cap.Bottom - 1, cap.Width, 1, Palette.Black * 0.5f);
        }
    }

    public void DrawText(in UiText t, MenuTab active)
    {
        for (var i = 0; i < Tabs.Length; i++)
        {
            var r = _rects[i];
            var on = Tabs[i].Tab == active;
            var y = (on ? r.Y : r.Y + 2) + 4f;
            t.Draw(Tabs[i].Label, r.X + 6, y, HudLayout.Body, on ? Palette.Gold : i == _hover ? Palette.Paper : Palette.Named("fog"));
            t.Draw(Tabs[i].Key, r.Right - 7.5f, y + 1f, HudLayout.Tiny, on ? Palette.Named("honey") : Palette.Named("tan"), TextAlign.Center);
        }
    }
}
