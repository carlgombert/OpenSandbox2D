using FreeTown.Core;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Scenes;

/// <summary>Short in-between scene after buying a ticket.</summary>
public sealed class RideScene : IScene
{
    private readonly SpriteFactory _sprites;
    private readonly PixelFont _font;
    private readonly EventBus _events;
    private readonly StartRideRequest _ride;
    private float _elapsed;

    public string Name => "Ride";

    public RideScene(
        SpriteFactory sprites,
        PixelFont font,
        EventBus events,
        in StartRideRequest ride)
    {
        _sprites = sprites;
        _font = font;
        _events = events;
        _ride = ride;
    }

    public void Enter() => _elapsed = 0f;

    public void Exit() { }

    public void Update(GameTime gameTime, in FrameInput input)
    {
        _elapsed += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_elapsed < _ride.DurationSeconds)
            return;

        _events.Publish(new MapChangeRequest(
            _ride.ToMapId,
            _ride.ToSpawnX,
            _ride.ToSpawnY));
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        var pixel = _sprites.WhitePixel;
        spriteBatch.Draw(
            pixel,
            new Rectangle(0, 0, Game1.VirtualWidth, Game1.VirtualHeight),
            Palette.Ink);

        var t = Math.Clamp(_elapsed / Math.Max(0.01f, _ride.DurationSeconds), 0f, 1f);
        var title = "ПОЕЗД / TRAIN";
        var route = $"{_ride.FromNameRu} → {_ride.ToNameRu}";
        var routeEn = $"{_ride.FromNameEn} → {_ride.ToNameEn}";
        var progress = $"[{new string('#', (int)(t * 12))}{new string('.', 12 - (int)(t * 12))}]";

        DrawCentered(spriteBatch, title, 80, Palette.Gold);
        DrawCentered(spriteBatch, route, 120, Palette.Paper);
        DrawCentered(spriteBatch, routeEn, 132, Palette.Fog);
        DrawCentered(spriteBatch, progress, 170, Palette.Pink);
    }

    private void DrawCentered(SpriteBatch spriteBatch, string text, int y, Color color)
    {
        var x = (Game1.VirtualWidth - _font.MeasureWidth(text)) / 2;
        _font.Draw(spriteBatch, text, x, y, color, 1);
    }
}
