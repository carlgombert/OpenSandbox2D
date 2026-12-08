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
    private float _pulse;

    public string Name => "Title";

    public TitleScene(SpriteFactory sprites, PixelFont font, EventBus events)
    {
        _sprites = sprites;
        _font = font;
        _events = events;
    }

    public void Enter() { }

    public void Exit() { }

    public void Update(GameTime gameTime, in FrameInput input)
    {
        _pulse += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (!input.LocalPlayer.Confirm)
            return;

        // Default town spawn; map file still defines the authoritative spawn if we pass matching coords.
        _events.Publish(new MapChangeRequest("town_center", 19, 15));
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        var pixel = _sprites.WhitePixel;
        spriteBatch.Draw(pixel, new Rectangle(0, 0, 480, 270), Palette.Night);
        spriteBatch.Draw(pixel, new Rectangle(0, 180, 480, 90), Palette.Ink);

        var title = "SVOBODNYI GOROD";
        var subtitle = "FREE TOWN";
        var hint = "ENTER OR SPACE TO WALK";

        var titleX = (480 - _font.MeasureWidth(title) * 2) / 2;
        _font.Draw(spriteBatch, title, titleX, 88, Palette.Paper, 2);

        var subX = (480 - _font.MeasureWidth(subtitle)) / 2;
        _font.Draw(spriteBatch, subtitle, subX, 120, Palette.Gold, 1);

        var alpha = 0.55f + 0.45f * MathF.Sin(_pulse * 3f);
        var hintColor = Palette.Fog * alpha;
        var hintX = (480 - _font.MeasureWidth(hint)) / 2;
        _font.Draw(spriteBatch, hint, hintX, 200, hintColor, 1);
    }
}
