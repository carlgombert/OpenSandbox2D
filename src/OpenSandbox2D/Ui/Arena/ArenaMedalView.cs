using OpenSandbox2D.Arena;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Arena;

/// <summary>
/// Renders animated top-center Arcade Medal popups during an Arena match
/// (First Blood, Headshot, Double/Triple/Multi-Kill, Killing Spree, Buzzkill, Revenge, Humiliation, Direct Impact).
/// </summary>
public sealed class ArenaMedalView
{
    private readonly UiPainter _paint;

    public ArenaMedalView(UiPainter paint)
    {
        _paint = paint;
    }

    public void DrawPixels(SpriteBatch sb, ArenaMatchState match, int localSimId)
    {
        using var seeThrough = ArenaHudStyle.Translucent(_paint);
        if (match.Medals.Active is not { } medal)
            return;

        float t = medal.Remaining / Math.Max(0.01f, medal.Duration);
        float alpha = t < 0.2f ? t / 0.2f : (t > 0.88f ? (1f - t) / 0.12f : 1f);
        int popY = 34 + (int)((1f - Math.Min(1f, (1f - t) * 7f)) * -6f);
        var box = new Rectangle(HudLayout.W / 2 - 74, popY, 148, 26);
        Color accent = Palette.TryNamed(medal.ColorKey, out var c) ? c : Palette.Gold;

        _paint.Rect(sb, box, Palette.Named("night") * (0.90f * alpha));
        _paint.Rect(sb, box.X, box.Y, box.Width, 2, accent * alpha);
        _paint.Rect(sb, box.X, box.Bottom - 1, box.Width, 1, accent * (0.6f * alpha));
        // Emblem diamond on left
        _paint.Rect(sb, box.X + 6, box.Y + 7, 12, 12, accent * (0.28f * alpha));
        _paint.Outline(sb, new Rectangle(box.X + 6, box.Y + 7, 12, 12), accent * alpha);
        _paint.Rect(sb, box.X + 10, box.Y + 11, 4, 4, accent * alpha);
    }

    public void DrawText(in UiText t, ArenaMatchState match, int localSimId)
    {
        if (match.Medals.Active is not { } medal)
            return;

        float frac = medal.Remaining / Math.Max(0.01f, medal.Duration);
        float alpha = frac < 0.2f ? frac / 0.2f : (frac > 0.88f ? (1f - frac) / 0.12f : 1f);
        int popY = 34 + (int)((1f - Math.Min(1f, (1f - frac) * 7f)) * -6f);
        Color accent = Palette.TryNamed(medal.ColorKey, out var c) ? c : Palette.Gold;

        t.Draw(medal.Title, HudLayout.W / 2 + 6, popY + 4, HudLayout.Body, accent * alpha, TextAlign.Center);
        t.Draw(medal.Subtitle, HudLayout.W / 2 + 6, popY + 14.5f, HudLayout.Tiny, Palette.Paper * alpha, TextAlign.Center);
    }
}
