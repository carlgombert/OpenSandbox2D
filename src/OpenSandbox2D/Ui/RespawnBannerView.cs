using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>Centre plaque while the player is down: seconds until they get up again.</summary>
public sealed class RespawnBannerView
{
    private const int Width = 120;
    private const int Height = 30;

    private readonly UiPainter _paint;

    public RespawnBannerView(UiPainter paint) => _paint = paint;

    private static Rectangle PanelRect => new((HudLayout.W - Width) / 2, HudLayout.H / 2 + 28, Width, Height);

    public void DrawPixels(SpriteBatch sb, HudState s)
    {
        if (s.RespawnSecondsLeft is not { } left)
            return;
        var r = PanelRect;
        _paint.Panel(sb, r, PanelStyle.Plaque);
        // bar empties as the respawn comes
        var bar = new Rectangle(r.X + 10, r.Bottom - 8, r.Width - 20, 3);
        _paint.Rect(sb, bar, Palette.Named("soot"));
        var full = s.RespawnSecondsTotal > 0f ? Math.Clamp(left / s.RespawnSecondsTotal, 0f, 1f) : 0f;
        var barColor = s.PlayerUnconscious ? Palette.Gold : Palette.Named("crimson");
        _paint.Rect(sb, bar.X, bar.Y, (int)(bar.Width * full), bar.Height, barColor);
    }

    public void DrawText(in UiText t, HudState s)
    {
        if (s.RespawnSecondsLeft is not { } left)
            return;
        var r = PanelRect;
        var titleColor = s.PlayerUnconscious ? Palette.Gold : Palette.Named("signalred");
        var verb = s.PlayerUnconscious ? "Waking up in" : "Respawning in";
        t.Draw(s.RespawnTitleEn ?? "YOU DIED", r.Center.X, r.Y + 4f, HudLayout.Body, titleColor, TextAlign.Center);
        t.Draw($"{verb} {(int)MathF.Ceiling(MathF.Max(0.01f, left))}", r.Center.X, r.Y + 13f, HudLayout.Tiny,
            Palette.Named("cream"), TextAlign.Center);
    }
}
