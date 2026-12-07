using FreeTown.Core;
using FreeTown.Entities;
using FreeTown.Rendering;
using FreeTown.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Scenes;

public sealed class WorldScene : IScene
{
    private readonly SpriteFactory _sprites;
    private readonly PixelFont _font;
    private readonly TileMap _map;
    private readonly Player _player;
    private readonly Camera _camera = new();

    public string Name => "World";
    public Player Player => _player;
    public Point PlayerTile => new(_player.TileX(_map.TileSize), _player.TileY(_map.TileSize));

    public WorldScene(SpriteFactory sprites, PixelFont font, TileMap map)
    {
        _sprites = sprites;
        _font = font;
        _map = map;
        var px = map.SpawnX * map.TileSize + (map.TileSize - Player.BodyWidth) / 2f;
        var py = map.SpawnY * map.TileSize + (map.TileSize - Player.BodyHeight) / 2f;
        _player = new Player(0, px, py);
    }

    public void Enter() { }

    public void Exit() { }

    public void Update(GameTime gameTime, in FrameInput input)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _player.Update(_map, input.LocalPlayer, dt);
        _camera.Follow(
            _player.X + Player.BodyWidth / 2f,
            _player.Y + Player.BodyHeight / 2f,
            Game1.VirtualWidth,
            Game1.VirtualHeight,
            _map.PixelWidth,
            _map.PixelHeight);
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        var pixel = _sprites.WhitePixel;
        var ts = _map.TileSize;
        var startTx = Math.Max(0, (int)(_camera.X / ts));
        var startTy = Math.Max(0, (int)(_camera.Y / ts));
        var endTx = Math.Min(_map.Width - 1, (int)((_camera.X + Game1.VirtualWidth) / ts));
        var endTy = Math.Min(_map.Height - 1, (int)((_camera.Y + Game1.VirtualHeight) / ts));

        for (var ty = startTy; ty <= endTy; ty++)
        {
            for (var tx = startTx; tx <= endTx; tx++)
            {
                var id = _map.TileAt(tx, ty);
                var color = TileColors.ForId(id);
                var dx = (int)(tx * ts - _camera.X);
                var dy = (int)(ty * ts - _camera.Y);
                spriteBatch.Draw(pixel, new Rectangle(dx, dy, ts, ts), color);

                // Light grid lines on path tiles for readability
                if (id == 2)
                    spriteBatch.Draw(pixel, new Rectangle(dx, dy, ts, 1), Palette.Slate);
            }
        }

        var px = (int)(_player.X - _camera.X);
        var py = (int)(_player.Y - _camera.Y);
        spriteBatch.Draw(
            pixel,
            new Rectangle(px, py, (int)Player.BodyWidth, (int)Player.BodyHeight),
            Palette.Gold);

        _font.Draw(spriteBatch, "WASD MOVE", 4, Game1.VirtualHeight - 12, Palette.Paper, 1);
    }
}
