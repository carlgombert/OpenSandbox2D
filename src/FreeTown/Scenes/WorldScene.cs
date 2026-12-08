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
    private readonly EventBus _events;
    private readonly IReadOnlyList<Npc> _npcs;
    private readonly Player _player;
    private readonly Camera _camera = new();
    private bool _onDoor;
    private Npc? _nearbyNpc;

    public string Name => $"World:{_map.Id}";
    public Player Player => _player;
    public Point PlayerTile => new(_player.TileX(_map.TileSize), _player.TileY(_map.TileSize));

    public WorldScene(
        SpriteFactory sprites,
        PixelFont font,
        TileMap map,
        EventBus events,
        IReadOnlyList<Npc> npcs,
        int? spawnTileX = null,
        int? spawnTileY = null)
    {
        _sprites = sprites;
        _font = font;
        _map = map;
        _events = events;
        _npcs = npcs.Where(n => n.MapId == map.Id).ToList();

        var sx = spawnTileX ?? map.SpawnX;
        var sy = spawnTileY ?? map.SpawnY;
        var px = sx * map.TileSize + (map.TileSize - Player.BodyWidth) / 2f;
        var py = sy * map.TileSize + (map.TileSize - Player.BodyHeight) / 2f;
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

        var tile = PlayerTile;
        _onDoor = _map.TryGetDoor(tile.X, tile.Y, out var door);
        _nearbyNpc = _npcs.FirstOrDefault(n => n.IsAdjacentTo(tile.X, tile.Y));

        if (!input.LocalPlayer.Confirm)
            return;

        if (_nearbyNpc is not null)
        {
            _events.Publish(new StartDialogueRequest(
                _nearbyNpc.DialogueId,
                _nearbyNpc.NameRu,
                _nearbyNpc.NameEn,
                _nearbyNpc.ColorKey));
            return;
        }

        if (_onDoor)
            _events.Publish(new MapChangeRequest(door.Target, door.SpawnX, door.SpawnY));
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
                if (_map.TryGetDoor(tx, ty, out _))
                    color = Palette.Teal;

                var dx = (int)(tx * ts - _camera.X);
                var dy = (int)(ty * ts - _camera.Y);
                spriteBatch.Draw(pixel, new Rectangle(dx, dy, ts, ts), color);

                if (id == 2)
                    spriteBatch.Draw(pixel, new Rectangle(dx, dy, ts, 1), Palette.Slate);
            }
        }

        foreach (var npc in _npcs)
        {
            var nx = (int)(npc.TileX * ts - _camera.X + 2);
            var ny = (int)(npc.TileY * ts - _camera.Y);
            spriteBatch.Draw(pixel, new Rectangle(nx, ny, 12, 16), NpcColor(npc.ColorKey));
        }

        var px = (int)(_player.X - _camera.X);
        var py = (int)(_player.Y - _camera.Y);
        spriteBatch.Draw(
            pixel,
            new Rectangle(px, py, (int)Player.BodyWidth, (int)Player.BodyHeight),
            Palette.Gold);

        if (_nearbyNpc is not null)
        {
            const string prompt = "TALK";
            var textX = (Game1.VirtualWidth - _font.MeasureWidth(prompt)) / 2;
            _font.Draw(spriteBatch, prompt, textX, 8, Palette.Pink, 1);
        }
        else if (_onDoor)
        {
            const string prompt = "ENTER";
            var textX = (Game1.VirtualWidth - _font.MeasureWidth(prompt)) / 2;
            _font.Draw(spriteBatch, prompt, textX, 8, Palette.Gold, 1);
        }
        else
        {
            _font.Draw(spriteBatch, "WASD MOVE", 4, Game1.VirtualHeight - 12, Palette.Paper, 1);
        }
    }

    private static Color NpcColor(string key) => key switch
    {
        "rust" => Palette.Rust,
        "river" => Palette.River,
        "pink" => Palette.Pink,
        _ => Palette.Teal
    };
}
