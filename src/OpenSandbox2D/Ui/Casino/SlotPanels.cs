using OpenSandbox2D.Casino;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Casino;

/// <summary>
/// Side panels of the slot machine close-up (pay table on the left, payline guide on the
/// right) plus the payline colors and line drawing shared with the reel window.
/// </summary>
public sealed class SlotPanels
{
    public static readonly Rectangle PayRect = new(6, 46, 116, 188);
    public static readonly Rectangle LinesRect = new(372, 46, 102, 188);
    private const int PayRowY = 64;
    private const int PayRowStep = 21;
    private const int GuideRowY = 66;
    private const int GuideRowStep = 33;
    private const int GuideCellW = 9;
    private const int GuideCellH = 7;

    private static readonly string[] LineColorNames = { "signalred", "neoncyan", "neongreen", "signalyellow", "neonpink" };

    private readonly CasinoPainter _paint;
    private readonly CasinoText _text;

    public SlotPanels(CasinoPainter paint, CasinoText text)
    {
        _paint = paint;
        _text = text;
    }

    public static Color LineColor(int line) => Palette.Named(LineColorNames[line % LineColorNames.Length]);

    public static string SymbolSprite(SlotSymbol s) => s switch
    {
        SlotSymbol.Cherry => "casino_slot_cherry",
        SlotSymbol.Lemon => "casino_slot_lemon",
        SlotSymbol.Plum => "casino_slot_plum",
        SlotSymbol.Bell => "casino_slot_bell",
        SlotSymbol.Bar => "casino_slot_bar",
        _ => "casino_slot_seven"
    };

    // ---------------- Pixels ----------------

    /// <param name="lit">Pay table rows to light up (symbol, count) for the win being shown.</param>
    public void DrawPixels(SpriteBatch sb, int activeLines, IReadOnlyCollection<(SlotSymbol, int)> lit, bool blinkOn)
    {
        _paint.Panel(sb, PayRect, Palette.Named("golddark"), 0.82f);
        var rows = SlotPaytable.Rows;
        for (var i = 0; i < rows.Count; i++)
        {
            var y = PayRowY + i * PayRowStep;
            var (symbol, count, _) = rows[i];
            if (lit.Contains((symbol, count)) && blinkOn)
            {
                _paint.Rect(sb, PayRect.X + 3, y + 1, PayRect.Width - 6, PayRowStep - 1, Palette.Named("golddark") * 0.55f);
                _paint.Outline(sb, new Rectangle(PayRect.X + 3, y + 1, PayRect.Width - 6, PayRowStep - 1), Palette.Gold);
            }

            // One icon per matching reel; reels that can show anything get a dim placeholder.
            for (var k = 0; k < SlotReels.Count; k++)
            {
                var x = IconX(k);
                if (k < count)
                    _paint.Sprite(sb, MiniSprite(symbol), x, y + 4);
                else
                    _paint.Rect(sb, x + 2, y + 9, 9, 3, Palette.Named("graphite"));
            }
        }

        _paint.Panel(sb, LinesRect, Palette.Named("golddark"), 0.82f);
        for (var line = 0; line < SlotReels.LineCount; line++)
        {
            var on = line < activeLines;
            var gx = GuideX;
            var gy = GuideRowY + line * GuideRowStep;
            for (var r = 0; r < SlotReels.Count; r++)
            for (var row = 0; row < 3; row++)
            {
                var cell = new Rectangle(gx + r * (GuideCellW + 1), gy + row * (GuideCellH + 1), GuideCellW, GuideCellH);
                _paint.Rect(sb, cell.X, cell.Y, cell.Width, cell.Height, on ? Palette.Named("ivory") * 0.9f : Palette.Named("graphite"));
            }

            var color = on ? LineColor(line) : Palette.Named("gunsmoke");
            var pts = new Vector2[SlotReels.Count];
            for (var r = 0; r < SlotReels.Count; r++)
            {
                var row = SlotReels.RowOf(line, r) + 1;
                pts[r] = new Vector2(
                    gx + r * (GuideCellW + 1) + GuideCellW / 2f,
                    gy + row * (GuideCellH + 1) + GuideCellH / 2f);
            }

            Polyline(sb, pts, color, 2, outline: false);
            BadgeRect(line, out var badge);
            Tab(sb, badge, line, on);
        }
    }

    private static int IconX(int reel) => PayRect.X + 8 + reel * 16;

    private static string MiniSprite(SlotSymbol s) => SymbolSprite(s).Replace("casino_slot_", "casino_slot_mini_");

    private static int GuideX => LinesRect.X + 36;

    private static void BadgeRect(int line, out Rectangle r) =>
        r = new Rectangle(LinesRect.X + 12, GuideRowY + line * GuideRowStep + 6, 14, 11);

    /// <summary>Numbered payline tab (also used beside the reel window).</summary>
    public void Tab(SpriteBatch sb, Rectangle r, int line, bool on)
    {
        var fill = on ? LineColor(line) : Palette.Named("graphite");
        var frame = on ? Palette.Named("void") : Palette.Named("gunsmoke");
        _paint.Rect(sb, r.X + 1, r.Y, r.Width - 2, r.Height, frame);
        _paint.Rect(sb, r.X, r.Y + 1, r.Width, r.Height - 2, frame);
        _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, fill);
        if (on)
            _paint.Rect(sb, r.X + 1, r.Y + 1, r.Width - 2, 1, Color.White * 0.45f);
    }

    /// <summary>Thick line through points, optionally with a dark 1px outline for contrast.</summary>
    public void Polyline(SpriteBatch sb, IReadOnlyList<Vector2> pts, Color color, int thick, bool outline)
    {
        if (outline)
        {
            for (var i = 0; i + 1 < pts.Count; i++)
                Segment(sb, pts[i], pts[i + 1], Palette.Named("void"), thick + 2);
        }

        for (var i = 0; i + 1 < pts.Count; i++)
            Segment(sb, pts[i], pts[i + 1], color, thick);
    }

    private void Segment(SpriteBatch sb, Vector2 a, Vector2 b, Color c, int thick)
    {
        var steps = (int)MathF.Ceiling(MathF.Max(MathF.Abs(b.X - a.X), MathF.Abs(b.Y - a.Y))) + 1;
        var half = thick / 2f;
        for (var i = 0; i <= steps; i++)
        {
            var p = Vector2.Lerp(a, b, i / (float)steps);
            _paint.Rect(sb, (int)MathF.Round(p.X - half), (int)MathF.Round(p.Y - half), thick, thick, c);
        }
    }

    // ---------------- Text ----------------

    public void DrawText(in UiText t, int activeLines, int coin)
    {
        t.Draw(_text.En("sl_pays"), PayRect.Center.X, PayRect.Y + 4, 6.5f, Palette.Gold, TextAlign.Center);
        var rows = SlotPaytable.Rows;
        for (var i = 0; i < rows.Count; i++)
        {
            var y = PayRowY + i * PayRowStep;
            var (_, count, mult) = rows[i];
            t.Draw(mult.ToString(), PayRect.Right - 7, y + 2, 8.5f, Palette.Gold, TextAlign.Right);
            t.Draw($"$ {mult * coin}", PayRect.Right - 7, y + 11.5f, 4.5f, Palette.Named("tan"), TextAlign.Right);
        }

        t.Draw(_text.En("sl_paylines"), LinesRect.Center.X, LinesRect.Y + 4, 6.5f, Palette.Gold, TextAlign.Center);
        for (var line = 0; line < SlotReels.LineCount; line++)
        {
            BadgeRect(line, out var badge);
            var on = line < activeLines;
            t.Draw((line + 1).ToString(), badge.Center.X, badge.Y + 2, 6f, on ? Palette.Named("ink") : Palette.Fog, TextAlign.Center, shadow: false);
        }
    }
}
