using FreeTown.Audio;
using FreeTown.Core;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Scenes;

public sealed class TitleScene : IScene
{
    private readonly SpriteFactory _sprites;
    private readonly PixelFont _font;
    private readonly EventBus _events;
    private readonly ISfxSink? _sfx;
    private float _pulse;

    public string Name => "Title";

    public TitleScene(SpriteFactory sprites, PixelFont font, EventBus events, ISfxSink? sfx = null)
    {
        _sprites = sprites;
        _font = font;
        _events = events;
        _sfx = sfx;
    }

    public void Enter() { }

    public void Exit() { }

    public void Update(GameTime gameTime, in FrameInput input)
    {
        _pulse += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (!input.LocalPlayer.Confirm)
            return;

        _sfx?.Play(WorldSfx.UiClick);
        // Default town spawn; map file still defines the authoritative spawn if we pass matching coords.
        _events.Publish(new MapChangeRequest("town_center", 40, 14));
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        var pixel = _sprites.WhitePixel;
        spriteBatch.Draw(pixel, new Rectangle(0, 0, 480, 270), Palette.Night);
        spriteBatch.Draw(pixel, new Rectangle(0, 180, 480, 90), Palette.Ink);

        string[] titleLines =
        [
            "KAFKAESQUE ADVENTURES",
            "IN TRANSNISTRIA AND",
            "THE GREATER EASTERN EUROPE",
        ];
        var hint = "ENTER OR SPACE TO WALK";

        const int titleScale = 2;
        const int linePitch = 22;
        var startY = 66;
        for (var i = 0; i < titleLines.Length; i++)
        {
            var line = titleLines[i];
            var lineX = (480 - _font.MeasureWidth(line) * titleScale) / 2;
            _font.Draw(spriteBatch, line, lineX, startY + i * linePitch, Palette.Paper, titleScale);
        }

        var alpha = 0.55f + 0.45f * MathF.Sin(_pulse * 3f);
        var hintColor = Palette.Fog * alpha;
        var hintX = (480 - _font.MeasureWidth(hint)) / 2;
        _font.Draw(spriteBatch, hint, hintX, 200, hintColor, 1);
    }
}
