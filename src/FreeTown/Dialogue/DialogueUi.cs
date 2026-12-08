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

    public string SpeakerRu { get; set; } = "";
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
    /// so TTF text stays sharp.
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
        var panelHeight = Math.Clamp(110 * scale, 160, screenBounds.Height / 2);
        var panelY = screenBounds.Bottom - panelHeight;
        var pad = 10 * scale;
        var portraitSize = 64 * scale;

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

        var nameSize = 18f * Math.Max(1f, scale * 0.55f);
        var bodySize = 16f * Math.Max(1f, scale * 0.55f);
        var subSize = 13f * Math.Max(1f, scale * 0.55f);
        var choiceSize = 14f * Math.Max(1f, scale * 0.55f);

        var textX = px + portraitSize + pad;
        float textY = py;
        _font.Draw(spriteBatch, SpeakerRu, new Vector2(textX, textY), Palette.Gold, nameSize);
        textY += nameSize + 2f;
        _font.Draw(spriteBatch, SpeakerEn, new Vector2(textX, textY), Palette.Fog, subSize);
        textY += subSize + 6f;
        _font.Draw(spriteBatch, node.Ru, new Vector2(textX, textY), Palette.Paper, bodySize);
        textY += bodySize + 2f;
        _font.Draw(spriteBatch, node.En, new Vector2(textX, textY), Palette.Fog, subSize);

        float choiceY = panelY + panelHeight - pad - choices.Count * (choiceSize + 4f);
        choiceY = Math.Max(choiceY, textY + 8f);
        for (var i = 0; i < choices.Count; i++)
        {
            var prefix = i == _selected ? ">" : " ";
            var label = $"{prefix}{i + 1}. {choices[i].Ru}  /  {choices[i].En}";
            var color = i == _selected ? Palette.Gold : Palette.Paper;
            _font.Draw(spriteBatch, label, new Vector2(screenBounds.X + pad, choiceY), color, choiceSize);
            choiceY += choiceSize + 4;
        }
    }

    private void DrawPortrait(SpriteBatch spriteBatch, string expression, Rectangle dest)
    {
        var id = SpriteDef.ResolvePortraitId(PortraitStem, expression, _sprites.HasDef);
        if (id is not null && _sprites.TryGet(id, out var tex))
        {
            spriteBatch.Draw(tex, dest, Color.White);
            return;
        }

        // Fallback: tinted block with simple face marks.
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
