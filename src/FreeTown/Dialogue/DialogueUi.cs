using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Dialogue;

public sealed class DialogueUi
{
    private readonly GameFont _font;
    private readonly SpriteFactory _sprites;
    private readonly Texture2D _pixel;
    private int _selected;

    public string SpeakerEn { get; set; } = "";
    public string ColorKey { get; set; } = "pink";
    public string PortraitStem { get; set; } = "";

    public DialogueUi(GameFont font, SpriteFactory sprites)
    {
        _font = font;
        _sprites = sprites;
        _pixel = sprites.WhitePixel;
    }

    public void ResetSelection() => _selected = 0;

    public void MoveSelection(int delta, int choiceCount)
    {
        if (choiceCount <= 0)
            return;
        _selected = (_selected + delta) % choiceCount;
        if (_selected < 0)
            _selected += choiceCount;
    }

    public void SetSelection(int index, int choiceCount)
    {
        if (choiceCount <= 0)
            return;
        _selected = Math.Clamp(index, 0, choiceCount - 1);
    }

    public int SelectedIndex => _selected;

    /// <summary>
    /// Draws in screen/backbuffer space (after the pixel world is upscaled)
    /// so TTF text stays sharp. English-only player-facing text.
    /// </summary>
    public void Draw(
        SpriteBatch spriteBatch,
        DialogueRunner runner,
        Rectangle screenBounds)
    {
        if (!runner.IsActive || runner.CurrentNode is null)
            return;

        var node = runner.CurrentNode;
        var choices = runner.VisibleChoices;
        if (_selected >= choices.Count)
            _selected = Math.Max(0, choices.Count - 1);

        var scale = Math.Max(1, screenBounds.Height / Game1.VirtualHeight);
        var pad = 10 * scale;
        var portraitSize = 64 * scale;
        var gap = 8f * Math.Max(1f, scale * 0.5f);

        var nameSize = 18f * Math.Max(1f, scale * 0.55f);
        var bodySize = 16f * Math.Max(1f, scale * 0.55f);
        var choiceSize = 14f * Math.Max(1f, scale * 0.55f);

        var textX = screenBounds.X + pad + portraitSize + pad;
        var textMaxW = Math.Max(80f, screenBounds.Right - pad - textX);

        if (choices.Count >= 5)
        {
            bodySize *= 0.92f;
            choiceSize *= 0.9f;
        }

        var enLines = Wrap(node.En, bodySize, textMaxW);

        var speakerBlock =
            nameSize + 6f +
            enLines.Count * (bodySize + 2f);

        var choiceLine = choiceSize + 5f;
        var choiceBlock = choices.Count * choiceLine;
        var contentColumn = Math.Max(portraitSize, speakerBlock);
        var needed = pad + contentColumn + gap + choiceBlock + pad;
        var maxPanel = (int)(screenBounds.Height * 0.72f);
        var minPanel = Math.Max(160, portraitSize + pad * 2 + (int)(choiceLine * 2));
        var panelHeight = (int)Math.Clamp(needed, minPanel, maxPanel);
        var panelY = screenBounds.Bottom - panelHeight;

        var innerBottom = panelY + panelHeight - pad;
        var choiceStartY = panelY + pad + contentColumn + gap;
        if (choiceStartY + choiceBlock > innerBottom && choices.Count > 0)
        {
            var available = Math.Max(choiceLine, innerBottom - (panelY + pad + portraitSize + gap));
            choiceSize = Math.Max(11f, (available / choices.Count) - 5f);
            choiceLine = choiceSize + 5f;
            choiceBlock = choices.Count * choiceLine;
            needed = pad + Math.Max(portraitSize, speakerBlock) + gap + choiceBlock + pad;
            panelHeight = (int)Math.Clamp(needed, minPanel, maxPanel);
            panelY = screenBounds.Bottom - panelHeight;
        }

        spriteBatch.Draw(
            _pixel,
            new Rectangle(screenBounds.X, panelY, screenBounds.Width, panelHeight),
            Palette.Ink * 0.94f);
        spriteBatch.Draw(
            _pixel,
            new Rectangle(screenBounds.X, panelY, screenBounds.Width, Math.Max(2, scale)),
            Palette.Gold);

        var px = screenBounds.X + pad;
        var py = panelY + pad;
        var portraitRect = new Rectangle(px, py, portraitSize, portraitSize);
        DrawPortrait(spriteBatch, node.Portrait, portraitRect);

        float textY = py;
        _font.Draw(spriteBatch, SpeakerEn, new Vector2(textX, textY), Palette.Gold, nameSize);
        textY += nameSize + 6f;
        foreach (var line in enLines)
        {
            _font.Draw(spriteBatch, line, new Vector2(textX, textY), Palette.Paper, bodySize);
            textY += bodySize + 2f;
        }

        var choiceY = Math.Max(py + portraitSize + gap, textY + gap);
        var choiceX = textX;
        for (var i = 0; i < choices.Count; i++)
        {
            var prefix = i == _selected ? ">" : " ";
            var label = $"{prefix}{i + 1}. {choices[i].En}";
            var wrapped = Wrap(label, choiceSize, screenBounds.Right - pad - choiceX);
            var color = i == _selected ? Palette.Gold : Palette.Paper;
            foreach (var line in wrapped)
            {
                if (choiceY + choiceSize > panelY + panelHeight - pad * 0.5f)
                    break;
                _font.Draw(spriteBatch, line, new Vector2(choiceX, choiceY), color, choiceSize);
                choiceY += choiceSize + 2f;
            }

            choiceY += 3f;
        }
    }

    private List<string> Wrap(string text, float size, float maxWidth)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            result.Add("");
            return result;
        }

        if (_font.Measure(text, size).X <= maxWidth)
        {
            result.Add(text);
            return result;
        }

        var words = text.Split(' ');
        var line = "";
        foreach (var word in words)
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            if (_font.Measure(candidate, size).X <= maxWidth || line.Length == 0)
            {
                line = candidate;
                continue;
            }

            result.Add(line);
            line = word;
        }

        if (line.Length > 0)
            result.Add(line);

        if (result.Count == 0)
            result.Add(text);
        return result;
    }

    private void DrawPortrait(SpriteBatch spriteBatch, string expression, Rectangle dest)
    {
        var id = SpriteDef.ResolvePortraitId(PortraitStem, expression, _sprites.HasDef);
        if (id is not null && _sprites.TryGet(id, out var tex))
        {
            spriteBatch.Draw(tex, dest, Color.White);
            return;
        }

        spriteBatch.Draw(_pixel, dest, Palette.Named(ColorKey));
        var eye = Math.Max(4, dest.Width / 10);
        spriteBatch.Draw(_pixel, new Rectangle(dest.X + dest.Width / 5, dest.Y + dest.Height / 4, eye, eye), Palette.Paper);
        spriteBatch.Draw(_pixel, new Rectangle(dest.X + dest.Width / 2, dest.Y + dest.Height / 4, eye, eye), Palette.Paper);
        spriteBatch.Draw(
            _pixel,
            new Rectangle(dest.X + dest.Width / 4, dest.Y + dest.Height * 2 / 3, dest.Width / 2, Math.Max(3, eye / 2)),
            Palette.Ink);
    }
}
