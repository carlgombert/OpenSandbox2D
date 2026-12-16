using OpenSandbox2D.Casino;
using OpenSandbox2D.Factory;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui.Casino;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static OpenSandbox2D.Ui.Factory.FactoryLayout;

namespace OpenSandbox2D.Ui.Factory;

/// <summary>
/// The memo on its clipboard. Text is wrapped during the text pass (it needs the font) and the
/// line boxes are kept, so the next pixel pass can draw bin tags and highlights behind them.
/// </summary>
public sealed class MemoBoard
{
    private const float RuleSize = 6f;
    private const float RuleLine = 7.5f;
    private const float StandingSize = 5.5f;
    private const float TagSize = 5.5f;

    private readonly record struct Entry(string RuleId, RectangleF Band, bool Amended);

    private readonly List<Entry> _entries = new();
    private float _ruleTop;
    private float _standingTop;

    private readonly struct RectangleF
    {
        public RectangleF(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public float X { get; }
        public float Y { get; }
        public float W { get; }
        public float H { get; }
        public Rectangle Snap() => new((int)MathF.Round(X), (int)MathF.Round(Y), (int)MathF.Round(W), (int)MathF.Round(H));
    }

    public void DrawPixels(SpriteBatch sb, CasinoPainter paint, SortFx fx, float time)
    {
        var board = Board;
        paint.Rect(sb, board.X + 3, board.Y + 3, board.Width, board.Height, Palette.Black * 0.45f);
        paint.Rect(sb, board.X, board.Y, board.Width, board.Height, Palette.Named("woodmid"));
        paint.Rect(sb, board.X, board.Y, board.Width, 1, Palette.Named("woodlight"));
        paint.Outline(sb, board, Palette.Named("bark"));

        var paper = Paper;
        paint.Rect(sb, paper.X + 1, paper.Y + 1, paper.Width, paper.Height, Palette.Named("sienna"));
        paint.Rect(sb, paper.X, paper.Y, paper.Width, paper.Height, Palette.Named("paper"));
        paint.Rect(sb, paper.X, paper.Bottom - 1, paper.Width, 1, Palette.Named("putty"));

        // Bulldog clip.
        var clipX = board.Center.X - 18;
        paint.Rect(sb, clipX, board.Y - 3, 36, 12, Palette.Named("steeldark"));
        paint.Rect(sb, clipX + 1, board.Y - 2, 34, 9, Palette.Named("steel"));
        paint.Rect(sb, clipX + 1, board.Y - 2, 34, 1, Palette.Named("chrome"));
        paint.Rect(sb, clipX + 12, board.Y - 7, 12, 4, Palette.Named("steeldark"));

        // Rule lines under the header.
        if (_ruleTop > 0f)
            paint.Rect(sb, paper.X + 5, (int)_ruleTop - 3, paper.Width - 10, 1, Palette.Named("putty"));
        if (_standingTop > 0f)
            paint.Rect(sb, paper.X + 5, (int)_standingTop - 2, paper.Width - 10, 1, Palette.Named("putty"));

        foreach (var e in _entries)
        {
            var band = e.Band.Snap();
            if (e.RuleId == fx.HighlightRuleId && (int)(fx.HighlightTime * 6f) % 2 == 0)
                paint.Rect(sb, band.X, band.Y, band.Width, band.Height, Palette.Named("rosy"));
            else if (e.Amended)
                paint.Rect(sb, band.X, band.Y, band.Width, band.Height, Palette.Named("lamplight") * (0.55f + 0.2f * MathF.Sin(time * 4f)));
        }
    }

    public void DrawText(in UiText t, SortMemo memo, CasinoText text, SortFx fx)
    {
        _entries.Clear();
        var paper = Paper;
        var x0 = paper.X + 6f;
        var width = paper.Width - 12f;
        var ink = Palette.Named("ink");
        var faint = Palette.Named("ash");

        var y = paper.Y + 5f;
        t.Draw(text.EnFormat("memo_header", memo.Number), x0, y, 8f, ink, shadow: false);
        y += 11f;
        t.Draw(text.En("memo_to"), x0, y, 5.5f, faint, shadow: false);
        y += 7f;
        if (!string.IsNullOrEmpty(memo.Subject))
        {
            t.Draw(text.EnFormat("memo_re", memo.Subject), x0, y, 5.5f, faint, shadow: false);
            y += 7f;
        }

        y += 4f;
        _ruleTop = y;
        t.Draw(text.En("memo_priority"), x0, y, 5f, Palette.Named("sienna"), shadow: false);
        y += 9f;

        for (var i = 0; i < memo.Rules.Count; i++)
        {
            var rule = memo.Rules[i];
            var amended = i == memo.AmendedIndex;
            t.Draw($"{i + 1}.", x0, y, RuleSize, amended ? Palette.Named("crimson") : ink, shadow: false);
            y = DrawRule(t, text, rule, x0 + 9f, y, width - 9f, RuleSize, RuleLine, amended);
            y += 3f;
        }

        y += 3f;
        _standingTop = y;
        t.Draw(text.En("standing"), x0, y, 5.5f, faint, shadow: false);
        y += 8f;
        foreach (var rule in memo.Standing)
            y = DrawRule(t, text, rule, x0, y, width, StandingSize, 7f, false) + 1f;

        t.Draw(text.En("signed"), paper.Right - 6f, paper.Bottom - 10f, 5.5f, faint, TextAlign.Right, shadow: false);
    }

    /// <summary>Wrapped rule text with its bin tag; returns the y below it.</summary>
    private float DrawRule(in UiText t, CasinoText text, SortRule rule, float x, float y, float width, float size, float lineH, bool amended)
    {
        var binName = text.En(BinTextId(rule.Bin));
        var tagW = t.Measure(binName, TagSize);
        var lines = Wrap(t, rule.En, size, width);
        var top = y;
        foreach (var line in lines)
        {
            t.Draw(line, x, y, size, Palette.Named("ink"), shadow: false);
            y += lineH;
        }

        // Tag at the end of the last line when it fits, else on a line of its own.
        var lastW = t.Measure(lines[^1], size);
        float tagX, tagY;
        if (lastW + 4f + tagW <= width)
        {
            tagX = x + width - tagW;
            tagY = y - lineH;
        }
        else
        {
            tagX = x + width - tagW;
            tagY = y;
            y += lineH;
        }

        t.Draw(binName, tagX, tagY + 0.5f, TagSize, BinInk(rule.Bin), shadow: false);

        _entries.Add(new Entry(
            rule.Id,
            new RectangleF(x - 11f, top - 1f, width + 13f, y - top + 1f),
            amended));
        return y;
    }

    public static List<string> Wrap(in UiText t, string text, float size, float maxWidth)
    {
        var lines = new List<string>();
        var current = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && t.Measure(candidate, size) > maxWidth)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0 || lines.Count == 0)
            lines.Add(current);
        return lines;
    }
}
