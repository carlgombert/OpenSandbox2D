using FreeTown.Core;
using FreeTown.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Scenes;

/// <summary>Short in-between scene after buying a ticket.</summary>
public sealed class RideScene : IScene
{
    private readonly SpriteFactory _sprites;
    private readonly GameFont _font;
    private readonly EventBus _events;
    private readonly StartRideRequest _ride;
    private float _elapsed;

    public string Name => "Ride";

    public RideScene(
        SpriteFactory sprites,
        GameFont font,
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
        var filled = (int)(t * 12);
        var progress = $"[{new string('#', filled)}{new string('.', 12 - filled)}]";

        DrawCentered(spriteBatch, "TRAIN", 80, Palette.Gold, 22f);
        DrawCentered(spriteBatch, $"{_ride.FromNameEn} → {_ride.ToNameEn}", 120, Palette.Paper, 16f);
        DrawCentered(spriteBatch, progress, 170, Palette.Pink, 16f);
    }

    private void DrawCentered(SpriteBatch spriteBatch, string text, int y, Color color, float size)
    {
        var width = _font.Measure(text, size).X;
        var x = (Game1.VirtualWidth - width) / 2f;
        _font.Draw(spriteBatch, text, new Vector2(x, y), color, size);
    }
}
