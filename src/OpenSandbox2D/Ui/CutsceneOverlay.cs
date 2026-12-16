using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

/// <summary>
/// Renders cinematic letterbox bars, fade-to-black, station/location banners, skip prompt,
/// and cutscene dialogue lines (two-pass: pixel chrome in virtual RT, crisp TTF text in screen space).
/// </summary>
public sealed class CutsceneOverlay
{
    private const int TopBarHeight = 26;
    private const int BottomBarHeight = 22;
    private const int DialogueMargin = 8;
    private const int PortraitBox = 56;
    private const float BodySize = 7.5f;
    private const float BodyLine = 10f;

    private readonly SpriteFactory _sprites;
    private readonly UiPainter _paint;
    private readonly UiText _measure;

    public CutsceneOverlay(SpriteFactory sprites, UiPainter paint, GameFont font)
    {
        _sprites = sprites;
        _paint = paint;
        _measure = UiText.Measurer(font);
    }

    public void DrawPixels(SpriteBatch batch, CutsceneRunner runner)
    {
        if (!runner.Active)
            return;

        var pixel = _sprites.WhitePixel;
        var w = Game1.VirtualWidth;
        var h = Game1.VirtualHeight;

        // 1) World fade-to-black (underneath letterbox bars so captions remain readable during cuts)
        if (runner.FadeAlpha > 0.001f)
            batch.Draw(pixel, new Rectangle(0, 0, w, h), Palette.Black * Math.Clamp(runner.FadeAlpha, 0f, 1f));
        if (runner.FlashAlpha > 0.001f)
            batch.Draw(pixel, new Rectangle(0, 0, w, h), Palette.Named(runner.FlashColor) * runner.FlashAlpha);

        // 2) Cinematic letterbox bars
        var barScale = runner.LetterboxProgress;
        if (barScale > 0.001f)
        {
            var barColor = Palette.Named("void");
            var ruleColor = Palette.Named("brassdark");
            var topH = (int)MathF.Round(TopBarHeight * barScale);
            var botH = (int)MathF.Round(BottomBarHeight * barScale);

            if (topH > 0)
            {
                batch.Draw(pixel, new Rectangle(0, 0, w, topH), barColor);
                batch.Draw(pixel, new Rectangle(0, topH - 1, w, 1), ruleColor * 0.75f);
            }

            if (botH > 0)
            {
                batch.Draw(pixel, new Rectangle(0, h - botH, w, botH), barColor);
                batch.Draw(pixel, new Rectangle(0, h - botH, w, 1), ruleColor * 0.75f);
            }
        }

        // 3) Optional cutscene dialogue line panel
        if (runner.ActiveLine is { } line)
        {
            var box = MeasureLineBox(line, out _);
            _paint.Panel(batch, box);

            if (!string.IsNullOrWhiteSpace(line.Portrait) && _sprites.TryGet(line.Portrait, out var portrait))
            {
                var pRect = new Rectangle(box.X + 8, box.Y + (box.Height - PortraitBox) / 2, PortraitBox, PortraitBox);
                batch.Draw(pixel, pRect, Palette.Named("ink"));
                batch.Draw(portrait, new Rectangle(pRect.X + 2, pRect.Y + 2, pRect.Width - 4, pRect.Height - 4), Color.White);
                DrawOutline(batch, pixel, pRect, Palette.Named("brassdark"));
            }
        }
    }

    public void DrawText(UiText text, CutsceneRunner runner)
    {
        if (!runner.Active)
            return;

        var w = Game1.VirtualWidth;
        var h = Game1.VirtualHeight;

        // 1) Top letterbox banner (e.g. "DEPARTING CENTRAL" / "THE 6:40 TO BEACH")
        if (!string.IsNullOrWhiteSpace(runner.BannerTitle) && runner.LetterboxProgress > 0.35f)
        {
            var hasSub = !string.IsNullOrWhiteSpace(runner.BannerSubtitle);
            var titleY = hasSub ? 4f : 8f;
            text.Draw(runner.BannerTitle!, w / 2f, titleY, 7.8f, Palette.Gold, TextAlign.Center);
            if (hasSub)
                text.Draw(runner.BannerSubtitle!, w / 2f, 14.5f, 5.4f, Palette.Fog, TextAlign.Center);
        }

        // 2) Bottom letterbox skip hint
        if (runner.Script is { Skippable: true } && runner.LetterboxProgress > 0.35f)
        {
            text.Draw("ESC TO SKIP", w - 10f, h - 14.5f, 5.2f, Palette.Ash, TextAlign.Right, shadow: false);
        }

        // 3) Cutscene dialogue line text
        if (runner.ActiveLine is { } line)
        {
            var box = MeasureLineBox(line, out var wrapped);
            var hasPortrait = !string.IsNullOrWhiteSpace(line.Portrait) && _sprites.HasDef(line.Portrait);
            var textX = hasPortrait ? box.X + 8 + PortraitBox + 8 : box.X + 10;
            var y = (float)box.Y + 7f;

            if (!string.IsNullOrWhiteSpace(line.SpeakerName))
            {
                text.Draw(line.SpeakerName.ToUpperInvariant(), textX, y, 6.2f, Palette.Gold);
                y += 10f;
            }

            foreach (var row in wrapped)
            {
                text.Draw(row, textX, y, BodySize, Palette.Paper);
                y += BodyLine;
            }

            text.Draw("SPACE / CLICK", box.Right - 8f, box.Bottom - 11f, 5.2f, Palette.Ash, TextAlign.Right, shadow: false);
        }
    }

    private Rectangle MeasureLineBox(CutsceneLineState line, out List<string> wrapped)
    {
        var hasPortrait = !string.IsNullOrWhiteSpace(line.Portrait) && _sprites.HasDef(line.Portrait);
        var boxW = Game1.VirtualWidth - DialogueMargin * 2;
        var textW = boxW - 20 - (hasPortrait ? PortraitBox + 8 : 0);
        wrapped = _measure.Wrap(line.TextEn, BodySize, textW);

        var nameH = string.IsNullOrWhiteSpace(line.SpeakerName) ? 0 : 11;
        var textH = nameH + (int)MathF.Ceiling(wrapped.Count * BodyLine) + 18;
        var minH = hasPortrait ? PortraitBox + 14 : 44;
        var boxH = Math.Max(minH, textH);
        var bottomY = Game1.VirtualHeight - BottomBarHeight - 6;
        return new Rectangle(DialogueMargin, bottomY - boxH, boxW, boxH);
    }

    private static void DrawOutline(SpriteBatch batch, Texture2D pixel, Rectangle r, Color color)
    {
        batch.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, 1), color);
        batch.Draw(pixel, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), color);
        batch.Draw(pixel, new Rectangle(r.X, r.Y, 1, r.Height), color);
        batch.Draw(pixel, new Rectangle(r.Right - 1, r.Y, 1, r.Height), color);
    }
}
