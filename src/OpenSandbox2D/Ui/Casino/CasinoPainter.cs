using OpenSandbox2D.Casino;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Casino;

/// <summary>Pixel-pass drawing for casino tables: cards, chips, buttons, panels. Virtual pixels.</summary>
public sealed class CasinoPainter
{
    public const int CardW = 32;
    public const int CardH = 42;
    public const int ChipW = 12;
    public const int ChipH = 8;
    public const int ChipStep = 2;
    public const int BigChip = 20;

    // Standard pip layouts: (column 0..2, row 0..6). Rows below the middle are drawn upside down.
    private static readonly (float Col, float Row)[][] PipLayouts =
    {
        Array.Empty<(float, float)>(),
        Array.Empty<(float, float)>(),
        new[] { (1f, 0f), (1f, 6f) },
        new[] { (1f, 0f), (1f, 3f), (1f, 6f) },
        new[] { (0f, 0f), (2f, 0f), (0f, 6f), (2f, 6f) },
        new[] { (0f, 0f), (2f, 0f), (1f, 3f), (0f, 6f), (2f, 6f) },
        new[] { (0f, 0f), (2f, 0f), (0f, 3f), (2f, 3f), (0f, 6f), (2f, 6f) },
        new[] { (0f, 0f), (2f, 0f), (1f, 1.5f), (0f, 3f), (2f, 3f), (0f, 6f), (2f, 6f) },
        new[] { (0f, 0f), (2f, 0f), (1f, 1.5f), (0f, 3f), (2f, 3f), (1f, 4.5f), (0f, 6f), (2f, 6f) },
        new[] { (0f, 0f), (2f, 0f), (0f, 2f), (2f, 2f), (1f, 3f), (0f, 4f), (2f, 4f), (0f, 6f), (2f, 6f) },
        new[] { (0f, 0f), (2f, 0f), (1f, 1f), (0f, 2f), (2f, 2f), (0f, 4f), (2f, 4f), (1f, 5f), (0f, 6f), (2f, 6f) },
    };

    private readonly SpriteFactory _sprites;
    private readonly Texture2D _pixel;

    public CasinoPainter(SpriteFactory sprites)
    {
        _sprites = sprites;
        _pixel = sprites.WhitePixel;
    }

    public SpriteFactory Sprites => _sprites;

    public void Rect(SpriteBatch sb, int x, int y, int w, int h, Color c) =>
        sb.Draw(_pixel, new Rectangle(x, y, w, h), c);

    public void Outline(SpriteBatch sb, Rectangle r, Color c, int t = 1)
    {
        Rect(sb, r.X, r.Y, r.Width, t, c);
        Rect(sb, r.X, r.Bottom - t, r.Width, t, c);
        Rect(sb, r.X, r.Y, t, r.Height, c);
        Rect(sb, r.Right - t, r.Y, t, r.Height, c);
    }

    /// <summary>Dark translucent panel with a gold frame (banners, badges).</summary>
    public void Panel(SpriteBatch sb, Rectangle r, Color frame, float alpha = 0.88f)
    {
        Rect(sb, r.X + 1, r.Y, r.Width - 2, r.Height, Palette.Named("soot") * alpha);
        Rect(sb, r.X, r.Y + 1, r.Width, r.Height - 2, Palette.Named("soot") * alpha);
        Rect(sb, r.X + 1, r.Y, r.Width - 2, 1, frame);
        Rect(sb, r.X + 1, r.Bottom - 1, r.Width - 2, 1, frame);
        Rect(sb, r.X, r.Y + 1, 1, r.Height - 2, frame);
        Rect(sb, r.Right - 1, r.Y + 1, 1, r.Height - 2, frame);
    }

    public void Sprite(SpriteBatch sb, string id, int x, int y, Color? tint = null, SpriteEffects fx = SpriteEffects.None)
    {
        var tex = _sprites.Get(id);
        sb.Draw(tex, new Vector2(x, y), null, tint ?? Color.White, 0f, Vector2.Zero, 1f, fx, 0f);
    }

    private void SpriteRegion(SpriteBatch sb, string id, Rectangle src, int x, int y, SpriteEffects fx = SpriteEffects.None)
    {
        var tex = _sprites.Get(id);
        sb.Draw(tex, new Vector2(x, y), src, Color.White, 0f, Vector2.Zero, 1f, fx, 0f);
    }

    // ---------------- Cards ----------------

    public void CardShadow(SpriteBatch sb, int x, int y, float alpha = 0.35f)
    {
        var c = Palette.Black * alpha;
        Rect(sb, x + 3, y + 2, CardW - 2, CardH, c);
        Rect(sb, x + 2, y + 3, CardW, CardH - 2, c);
    }

    /// <summary>
    /// Draws a card at (x, y). <paramref name="widthScale"/> squashes it horizontally around its
    /// centre for flip animations; details are only drawn at full width.
    /// </summary>
    public void Card(SpriteBatch sb, Card card, int x, int y, bool faceUp, float widthScale = 1f, float alpha = 1f)
    {
        var id = faceUp ? "casino_card_face" : "casino_card_back";
        if (widthScale < 0.999f)
        {
            var w = Math.Max(1, (int)MathF.Round(CardW * widthScale));
            var dx = x + (CardW - w) / 2;
            sb.Draw(_sprites.Get(id), new Rectangle(dx, y, w, CardH), Color.White * alpha);
            return;
        }

        sb.Draw(_sprites.Get(id), new Vector2(x, y), Color.White * alpha);
        if (!faceUp)
            return;

        var red = card.Suit is 1 or 2;
        var ranks = red ? "casino_ranks_red" : "casino_ranks_black";
        var rankW = card.Rank == 10 ? 7 : 5;
        var rankSrc = new Rectangle((card.Rank - 1) * 7, 0, rankW, 7);
        var smallSrc = new Rectangle(card.Suit * 5, 0, 5, 5);

        // Corner indexes: top-left upright, bottom-right rotated.
        SpriteRegion(sb, ranks, rankSrc, x + 2, y + 2);
        SpriteRegion(sb, "casino_suits_small", smallSrc, x + 2, y + 10);
        var flip = SpriteEffects.FlipHorizontally | SpriteEffects.FlipVertically;
        SpriteRegion(sb, ranks, rankSrc, x + CardW - 2 - rankW, y + CardH - 2 - 7, flip);
        SpriteRegion(sb, "casino_suits_small", smallSrc, x + CardW - 2 - 5, y + CardH - 10 - 5, flip);

        if (card.Rank == 1)
        {
            SpriteRegion(sb, "casino_suits_large", new Rectangle(card.Suit * 11, 0, 11, 11), x + 10, y + 15);
            return;
        }

        if (card.Rank >= 11)
        {
            DrawCourt(sb, card, x, y, red);
            return;
        }

        foreach (var (col, row) in PipLayouts[card.Rank])
        {
            var px = x + 8 + (int)(col * 5);
            var py = y + 5 + (int)MathF.Round(row * 4f);
            SpriteRegion(sb, "casino_suits_small", smallSrc, px, py, row > 3f ? SpriteEffects.FlipVertically : SpriteEffects.None);
        }
    }

    private void DrawCourt(SpriteBatch sb, Card card, int x, int y, bool red)
    {
        var frame = new Rectangle(x + 8, y + 5, 16, 32);
        Rect(sb, frame.X, frame.Y, frame.Width, frame.Height, Palette.Named("linen"));
        Outline(sb, frame, Palette.Named(red ? "crimson" : "navy"));
        var rank = card.Rank switch { 11 => "j", 12 => "q", _ => "k" };
        Sprite(sb, $"casino_court_{rank}_{(red ? "red" : "black")}", frame.X + 2, frame.Y + 2);
        SpriteRegion(sb, "casino_suits_medium", new Rectangle(card.Suit * 7, 0, 7, 7), frame.X + 5, frame.Y + 21);
    }

    // ---------------- Chips ----------------

    /// <summary>Stack of small 3/4 chips; (cx, bottom) is the base centre.</summary>
    public void ChipStackAt(SpriteBatch sb, IReadOnlyList<int> chips, int cx, int bottom, float alpha = 1f, int maxVisible = 10)
    {
        if (chips.Count == 0)
            return;

        Rect(sb, cx - 5, bottom - 1, 11, 2, Palette.Black * (0.35f * alpha));
        var n = Math.Min(chips.Count, maxVisible);
        for (var i = 0; i < n; i++)
            Sprite(sb, ChipSprite(chips[i]), cx - ChipW / 2, bottom - ChipH - i * ChipStep, Color.White * alpha);
    }

    /// <summary>Height in pixels of a drawn stack (for placing labels above it).</summary>
    public static int StackHeight(int count, int maxVisible = 10) =>
        count == 0 ? 0 : ChipH + (Math.Min(count, maxVisible) - 1) * ChipStep;

    public static string ChipSprite(int value) => value switch
    {
        >= 100 => "casino_chip_100",
        >= 50 => "casino_chip_50",
        >= 25 => "casino_chip_25",
        >= 10 => "casino_chip_10",
        _ => "casino_chip_5"
    };

    public static string BigChipSprite(int value) => ChipSprite(value).Replace("casino_chip_", "casino_chip_big_");

    /// <summary>Rack chip; lifted and ringed when selected/hovered.</summary>
    public void BigChipAt(SpriteBatch sb, int value, int x, int y, bool selected, bool hovered, bool enabled)
    {
        var lift = selected ? 3 : hovered ? 1 : 0;
        Rect(sb, x + 3, y + BigChip - 1, BigChip - 6, 2, Palette.Black * 0.45f);
        var tint = enabled ? Color.White : Color.White * 0.45f;
        Sprite(sb, BigChipSprite(value), x, y - lift, tint);
        if (selected)
        {
            var c = Palette.Named("lamplight");
            Rect(sb, x + 6, y - lift - 2, 8, 1, c);
            Rect(sb, x + 6, y - lift + BigChip + 1, 8, 1, c);
            Rect(sb, x - 2, y - lift + 6, 1, 8, c);
            Rect(sb, x + BigChip + 1, y - lift + 6, 1, 8, c);
        }
    }

    // ---------------- Buttons ----------------

    public void Button(SpriteBatch sb, Rectangle r, bool enabled, bool hovered)
    {
        Color body, top, bottom, frame;
        if (!enabled)
        {
            body = Palette.Named("graphite");
            top = Palette.Named("gunsmoke");
            bottom = Palette.Named("soot");
            frame = Palette.Named("slate");
        }
        else if (hovered)
        {
            body = Palette.Named("crimson");
            top = Palette.Named("signalred");
            bottom = Palette.Named("wine");
            frame = Palette.Named("lamplight");
        }
        else
        {
            body = Palette.Named("wine");
            top = Palette.Named("crimson");
            bottom = Palette.Named("oxblood");
            frame = Palette.Named("gold");
        }

        Rect(sb, r.X + 1, r.Bottom, r.Width - 1, 1, Palette.Black * 0.5f);
        Rect(sb, r.X + 1, r.Y, r.Width - 2, r.Height, frame);
        Rect(sb, r.X, r.Y + 1, r.Width, r.Height - 2, frame);
        Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, body);
        Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, 1, top);
        Rect(sb, r.X + 1, r.Bottom - 2, r.Width - 2, 1, bottom);
    }
}
