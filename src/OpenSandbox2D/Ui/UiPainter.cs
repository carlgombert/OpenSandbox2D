using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

public enum PanelStyle
{
    /// <summary>Main windows: dark enamel with a bevelled brass frame.</summary>
    Window,
    /// <summary>Small HUD plaques: translucent, thin frame.</summary>
    Plaque,
    /// <summary>Notes and signs: cream paper.</summary>
    Paper
}

public enum SlotLook
{
    Normal,
    Hover,
    Selected,
    Disabled
}

/// <summary>
/// Pixel-art UI primitives drawn into the 480×270 render target (point sampled, unlit).
/// Every colour comes from the palette. Text goes through <see cref="UiText"/> in a second pass.
/// </summary>
public sealed class UiPainter
{
    public const int Slot = 20;
    public const int SlotPitch = 22;

    private readonly SpriteFactory _sprites;
    private readonly Texture2D _pixel;
    private readonly Color _soot, _coal, _ink, _night, _graphite, _gunmetal, _gunsmoke, _slate;
    private readonly Color _brassDark, _brass, _gold, _honey, _cream;
    private readonly Color _oxblood, _maroon, _wine, _crimson;
    private readonly Color _paper, _linen, _tan, _sepia, _white;

    public UiPainter(SpriteFactory sprites)
    {
        _sprites = sprites;
        _pixel = sprites.WhitePixel;
        _soot = Palette.Named("soot");
        _coal = Palette.Named("coal");
        _ink = Palette.Named("ink");
        _night = Palette.Named("night");
        _graphite = Palette.Named("graphite");
        _gunmetal = Palette.Named("gunmetal");
        _gunsmoke = Palette.Named("gunsmoke");
        _slate = Palette.Named("slate");
        _brassDark = Palette.Named("brassdark");
        _brass = Palette.Named("brass");
        _gold = Palette.Named("gold");
        _honey = Palette.Named("honey");
        _cream = Palette.Named("cream");
        _oxblood = Palette.Named("oxblood");
        _maroon = Palette.Named("maroon");
        _wine = Palette.Named("wine");
        _crimson = Palette.Named("crimson");
        _paper = Palette.Named("paper");
        _linen = Palette.Named("linen");
        _tan = Palette.Named("tan");
        _sepia = Palette.Named("sepia");
        _white = Palette.Named("white");
    }

    public SpriteFactory Sprites => _sprites;

    /// <summary>Opacity multiplier for everything this painter draws (1 = as given; the arena HUD lowers it).</summary>
    public float Alpha { get; set; } = 1f;

    public void Rect(SpriteBatch sb, int x, int y, int w, int h, Color c)
    {
        if (w > 0 && h > 0)
            sb.Draw(_pixel, new Rectangle(x, y, w, h), Alpha >= 1f ? c : c * Alpha);
    }

    public void Rect(SpriteBatch sb, Rectangle r, Color c) => Rect(sb, r.X, r.Y, r.Width, r.Height, c);

    public void Outline(SpriteBatch sb, Rectangle r, Color c)
    {
        Rect(sb, r.X, r.Y, r.Width, 1, c);
        Rect(sb, r.X, r.Bottom - 1, r.Width, 1, c);
        Rect(sb, r.X, r.Y, 1, r.Height, c);
        Rect(sb, r.Right - 1, r.Y, 1, r.Height, c);
    }

    /// <summary>Rectangle with its four corner pixels cut (soft corners).</summary>
    private void Rounded(SpriteBatch sb, Rectangle r, Color c)
    {
        Rect(sb, r.X + 1, r.Y, r.Width - 2, r.Height, c);
        Rect(sb, r.X, r.Y + 1, 1, r.Height - 2, c);
        Rect(sb, r.Right - 1, r.Y + 1, 1, r.Height - 2, c);
    }

    public void Panel(SpriteBatch sb, Rectangle r, PanelStyle style = PanelStyle.Window)
    {
        switch (style)
        {
            case PanelStyle.Window:
                // drop shadow, dark rim, brass bevel, inner rim, enamel fill
                Rounded(sb, new Rectangle(r.X + 2, r.Y + 2, r.Width, r.Height), Palette.Black * 0.45f);
                Rounded(sb, r, _coal);
                var bevel = Inset(r, 1);
                Rect(sb, bevel, _brassDark);
                Rect(sb, bevel.X, bevel.Y, bevel.Width - 1, 1, _gold);
                Rect(sb, bevel.X, bevel.Y, 1, bevel.Height - 1, _brass);
                var rim = Inset(r, 2);
                Rect(sb, rim, _soot);
                var fill = Inset(r, 3);
                Rect(sb, fill, _ink);
                Rect(sb, fill.X, fill.Y, fill.Width, 1, _night);
                CornerStuds(sb, r);
                break;
            case PanelStyle.Plaque:
                Rounded(sb, new Rectangle(r.X + 1, r.Y + 1, r.Width, r.Height), Palette.Black * 0.35f);
                Rounded(sb, r, _coal * 0.92f);
                var inner = Inset(r, 1);
                Rect(sb, inner, _ink * 0.88f);
                Rect(sb, inner.X, inner.Y, inner.Width, 1, _gunmetal * 0.9f);
                Rect(sb, inner.X, inner.Bottom - 1, inner.Width, 1, _soot);
                break;
            case PanelStyle.Paper:
                Rounded(sb, new Rectangle(r.X + 2, r.Y + 2, r.Width, r.Height), Palette.Black * 0.4f);
                Rounded(sb, r, _sepia);
                var sheet = Inset(r, 1);
                Rect(sb, sheet, _paper);
                Rect(sb, sheet.X, sheet.Y, sheet.Width, 1, _white);
                Rect(sb, sheet.X, sheet.Bottom - 2, sheet.Width, 2, _linen);
                // a pin at the top
                Rect(sb, r.Center.X - 1, r.Y - 1, 3, 3, _crimson);
                Rect(sb, r.Center.X - 1, r.Y - 1, 1, 1, Palette.Named("coral"));
                break;
        }
    }

    /// <summary>Red title strip across the top of a window; returns the strip rect.</summary>
    public Rectangle Header(SpriteBatch sb, Rectangle window, int height = 13)
    {
        var r = new Rectangle(window.X + 3, window.Y + 3, window.Width - 6, height);
        Rect(sb, r, _maroon);
        Rect(sb, r.X, r.Y, r.Width, 1, _crimson);
        Rect(sb, r.X, r.Bottom - 1, r.Width, 1, _oxblood);
        Rect(sb, r.X, r.Bottom, r.Width, 1, _brassDark);
        // small star on the left of the strip
        var sx = r.X + 4;
        var sy = r.Y + r.Height / 2 - 2;
        Rect(sb, sx + 2, sy, 1, 5, _gold);
        Rect(sb, sx, sy + 2, 5, 1, _gold);
        Rect(sb, sx + 1, sy + 1, 3, 3, _honey);
        return r;
    }

    public void Divider(SpriteBatch sb, int x, int y, int w)
    {
        Rect(sb, x, y, w, 1, _soot);
        Rect(sb, x, y + 1, w, 1, _gunmetal * 0.7f);
    }

    /// <summary>Recessed item slot. Selected slots get a gold frame with corner ticks.</summary>
    public void SlotBox(SpriteBatch sb, Rectangle r, SlotLook look)
    {
        var fill = look switch
        {
            SlotLook.Hover => _graphite,
            SlotLook.Selected => _night,
            SlotLook.Disabled => _soot * 0.7f,
            _ => _soot
        };
        Rect(sb, r, fill);
        Rect(sb, r.X, r.Y, r.Width, 1, _coal);
        Rect(sb, r.X, r.Y, 1, r.Height, _coal);
        Rect(sb, r.X + 1, r.Bottom - 1, r.Width - 1, 1, _gunmetal);
        Rect(sb, r.Right - 1, r.Y + 1, 1, r.Height - 1, _gunmetal);

        if (look == SlotLook.Selected)
        {
            var o = Inset(r, -1);
            Outline(sb, o, _gold);
            Rect(sb, o.X, o.Y, 3, 1, _cream);
            Rect(sb, o.X, o.Y, 1, 3, _cream);
            Rect(sb, o.Right - 3, o.Bottom - 1, 3, 1, _brass);
            Rect(sb, o.Right - 1, o.Bottom - 3, 1, 3, _brass);
        }
        else if (look == SlotLook.Hover)
        {
            Outline(sb, r, _gunsmoke);
        }
    }

    /// <summary>Raised button in the casino style (red enamel, gold frame).</summary>
    public void Button(SpriteBatch sb, Rectangle r, bool enabled, bool hovered)
    {
        Color body, top, bottom, frame;
        if (!enabled)
            (body, top, bottom, frame) = (_graphite, _gunmetal, _soot, _slate);
        else if (hovered)
            (body, top, bottom, frame) = (_crimson, Palette.Named("signalred"), _wine, Palette.Named("lamplight"));
        else
            (body, top, bottom, frame) = (_wine, _crimson, _oxblood, _gold);

        Rect(sb, r.X + 1, r.Bottom, r.Width - 1, 1, Palette.Black * 0.5f);
        Rounded(sb, r, frame);
        var b = Inset(r, 1);
        Rect(sb, b, body);
        Rect(sb, b.X, b.Y, b.Width, 1, top);
        Rect(sb, b.X, b.Bottom - 1, b.Width, 1, bottom);
    }

    /// <summary>Keyboard keycap; width fits the label measured by the caller.</summary>
    public void KeyCap(SpriteBatch sb, Rectangle r)
    {
        Rounded(sb, new Rectangle(r.X, r.Y + 1, r.Width, r.Height), _gunsmoke);
        Rounded(sb, r, _cream);
        Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, _paper);
        Rect(sb, r.X + 1, r.Bottom - 2, r.Width - 2, 1, _tan);
    }

    /// <summary>Filled bar with a dark trough (used for timers and the dialogue name tab).</summary>
    public void Tab(SpriteBatch sb, Rectangle r, Color fill, Color light, Color dark)
    {
        Rounded(sb, new Rectangle(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 1), _coal);
        Rect(sb, r, fill);
        Rect(sb, r.X, r.Y, r.Width, 1, light);
        Rect(sb, r.X, r.Bottom - 1, r.Width, 1, dark);
    }

    public void Sprite(SpriteBatch sb, string id, int x, int y, float alpha = 1f, int scale = 1)
    {
        if (!_sprites.TryGet(id, out var tex))
            return;
        sb.Draw(tex, new Rectangle(x, y, tex.Width * scale, tex.Height * scale), Color.White * (alpha * Alpha));
    }

    /// <summary>Part of a sprite (e.g. a face cropped out of a portrait), drawn 1:1 at (x, y).</summary>
    public void SpriteRegion(SpriteBatch sb, string id, Rectangle source, int x, int y, Color tint)
    {
        if (!_sprites.TryGet(id, out var tex))
            return;
        var src = Rectangle.Intersect(source, tex.Bounds);
        sb.Draw(tex, new Rectangle(x + src.X - source.X, y + src.Y - source.Y, src.Width, src.Height), src, Alpha >= 1f ? tint : tint * Alpha);
    }

    /// <summary>Item icon centred in a box; unknown ids fall back to <c>icon_unknown</c>.</summary>
    public void Icon(SpriteBatch sb, string id, Rectangle box, float alpha = 1f, int scale = 1)
    {
        if (!_sprites.TryGet(id, out var tex) && !_sprites.TryGet("icon_unknown", out tex))
            return;
        var w = tex.Width * scale;
        var h = tex.Height * scale;
        var x = box.X + (box.Width - w) / 2;
        var y = box.Y + (box.Height - h) / 2;
        sb.Draw(tex, new Rectangle(x + scale, y + scale, w, h), Palette.Black * (0.35f * alpha * Alpha));
        sb.Draw(tex, new Rectangle(x, y, w, h), Color.White * (alpha * Alpha));
    }

    public void Hearts(SpriteBatch sb, int x, int y, int current, int max, int spacing = 10)
    {
        if (max > 10)
        {
            // Normalize granular HP pools (e.g. 100 HP) to 5 hearts with half-heart steps.
            var halves = max <= 0 ? 0 : (int)MathF.Ceiling(Math.Clamp(current, 0, max) * 10f / max);
            for (var i = 0; i < 5; i++)
            {
                var sprite = halves >= (i + 1) * 2 ? "ui_heart_full"
                    : halves == i * 2 + 1 ? "ui_heart_half"
                    : "ui_heart_empty";
                Sprite(sb, sprite, x + i * spacing, y);
            }
            return;
        }

        for (var i = 0; i < max; i++)
            Sprite(sb, i < current ? "ui_heart_full" : "ui_heart_empty", x + i * spacing, y);
    }

    /// <summary>Beveled granular HP bar with 25% notches and optional bleeding/critical pulse.</summary>
    public void HealthBar(SpriteBatch sb, Rectangle r, int current, int max, bool bleeding = false, float clock = 0f)
    {
        var ratio = max > 0 ? Math.Clamp((float)current / max, 0f, 1f) : 0f;
        var pulse = ((int)(clock * 8f) & 1) == 0;
        var frame = bleeding && pulse ? Palette.Named("signalred") : _coal;
        Outline(sb, Inset(r, -1), frame);
        Rect(sb, r, _soot);

        var fill = current > 0 ? Math.Max(1, (int)MathF.Round(r.Width * ratio)) : 0;
        if (fill > 0)
        {
            Color body, top;
            if (ratio > 0.6f)
                (body, top) = (Palette.Named("emerald"), Palette.Named("signalgreen"));
            else if (ratio > 0.3f)
                (body, top) = (_gold, _honey);
            else
                (body, top) = (pulse ? Palette.Named("signalred") : _crimson, Palette.Named("coral"));

            Rect(sb, r.X, r.Y, fill, r.Height, body);
            Rect(sb, r.X, r.Y, fill, 1, top);
            Rect(sb, r.X, r.Bottom - 1, fill, 1, _oxblood * 0.45f);
        }

        // Quarter notches for fast visual reading of 100-HP health.
        for (var q = 1; q <= 3; q++)
        {
            var nx = r.X + r.Width * q / 4;
            Rect(sb, nx, r.Y, 1, r.Height, _coal * 0.45f);
        }
    }

    /// <summary>Square close button with a pixel X, for window headers.</summary>
    public void CloseButton(SpriteBatch sb, Rectangle r, bool hovered)
    {
        Rounded(sb, r, hovered ? Palette.Named("lamplight") : _oxblood);
        var b = Inset(r, 1);
        Rect(sb, b, hovered ? _crimson : _wine);
        Rect(sb, b.X, b.Y, b.Width, 1, hovered ? Palette.Named("signalred") : _crimson);
        var c = hovered ? _white : _cream;
        for (var i = 0; i < b.Width - 4; i++)
        {
            Rect(sb, b.X + 2 + i, b.Y + 2 + i, 1, 1, c);
            Rect(sb, b.Right - 3 - i, b.Y + 2 + i, 1, 1, c);
        }
    }

    /// <summary>Vertical scrollbar: trough plus a brass thumb covering <paramref name="size"/> of it from <paramref name="start"/> (0..1).</summary>
    public void Scrollbar(SpriteBatch sb, Rectangle track, float start, float size)
    {
        Rect(sb, track, _soot);
        Outline(sb, track, _coal);
        var h = Math.Max(6, (int)MathF.Round(track.Height * Math.Clamp(size, 0f, 1f)));
        var y = track.Y + (int)MathF.Round((track.Height - h) * Math.Clamp(start, 0f, 1f));
        var thumb = new Rectangle(track.X, y, track.Width, h);
        Rect(sb, thumb, _brassDark);
        Rect(sb, thumb.X, thumb.Y, thumb.Width, 1, _gold);
        Rect(sb, thumb.X, thumb.Y, 1, thumb.Height, _brass);
    }

    /// <summary>Small left/right arrow button for paging a strip.</summary>
    public void ArrowButton(SpriteBatch sb, Rectangle r, bool left, bool enabled, bool hovered)
    {
        Button(sb, r, enabled, hovered);
        var c = enabled ? _cream : _slate;
        var cx = r.Center.X;
        var cy = r.Center.Y;
        for (var i = 0; i < 3; i++)
            Rect(sb, left ? cx - 1 + i : cx + 1 - i, cy - i, 1, i * 2 + 1, c);
    }

    public static Rectangle Inset(Rectangle r, int n) =>
        new(r.X + n, r.Y + n, r.Width - n * 2, r.Height - n * 2);

    private void CornerStuds(SpriteBatch sb, Rectangle r)
    {
        foreach (var (x, y) in new[] { (r.X + 1, r.Y + 1), (r.Right - 3, r.Y + 1), (r.X + 1, r.Bottom - 3), (r.Right - 3, r.Bottom - 3) })
        {
            Rect(sb, x, y, 2, 2, _brass);
            Rect(sb, x, y, 1, 1, _cream);
            Rect(sb, x + 1, y + 1, 1, 1, _brassDark);
        }
    }
}
