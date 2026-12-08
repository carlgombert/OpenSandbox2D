using FreeTown.Combat;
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
    private readonly List<Npc> _npcs;
    private readonly Player _player;
    private readonly Camera _camera = new();
    private readonly Weapon _weapon;
    private readonly List<Projectile> _projectiles = new();
    private float _fireCooldown;
    private bool _onDoor;
    private Npc? _nearbyNpc;

    public string Name => $"World:{_map.Id}";
    public Player Player => _player;
    public Camera Camera => _camera;
    public Point PlayerTile => new(_player.TileX(_map.TileSize), _player.TileY(_map.TileSize));

    public WorldScene(
        SpriteFactory sprites,
        PixelFont font,
        TileMap map,
        EventBus events,
        IReadOnlyList<Npc> npcs,
        Weapon weapon,
        int? spawnTileX = null,
        int? spawnTileY = null)
    {
        _sprites = sprites;
        _font = font;
        _map = map;
        _events = events;
        _weapon = weapon;
        _npcs = npcs.Where(n => n.MapId == map.Id).ToList();

        var sx = spawnTileX ?? map.SpawnX;
        var sy = spawnTileY ?? map.SpawnY;
        var px = sx * map.TileSize + (map.TileSize - Player.BodyWidth) / 2f;
        var py = sy * map.TileSize + (map.TileSize - Player.BodyHeight) / 2f;
        _player = new Player(0, px, py);
    }

    public void Enter() { }

    public void Exit() { }

    public bool TryVirtualToWorld(float virtualX, float virtualY, out float worldX, out float worldY)
    {
        worldX = virtualX + _camera.X;
        worldY = virtualY + _camera.Y;
        return true;
    }

    public void Update(GameTime gameTime, in FrameInput input)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _fireCooldown = Math.Max(0f, _fireCooldown - dt);

        _player.Update(_map, input.LocalPlayer, dt);
        _camera.Follow(
            _player.X + Player.BodyWidth / 2f,
            _player.Y + Player.BodyHeight / 2f,
            Game1.VirtualWidth,
            Game1.VirtualHeight,
            _map.PixelWidth,
            _map.PixelHeight);

        TryFire(input.LocalPlayer);
        UpdateProjectiles(dt);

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
            if (npc.IsDead)
                continue;
            var nx = (int)(npc.TileX * ts - _camera.X + 2);
            var ny = (int)(npc.TileY * ts - _camera.Y);
            spriteBatch.Draw(pixel, new Rectangle(nx, ny, 12, 16), NpcColor(npc.ColorKey));
        }

        foreach (var p in _projectiles)
        {
            if (!p.Alive)
                continue;
            var bx = (int)(p.X - _camera.X - 1);
            var by = (int)(p.Y - _camera.Y - 1);
            spriteBatch.Draw(pixel, new Rectangle(bx, by, 3, 3), Palette.Gold);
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
            _font.Draw(spriteBatch, "WASD MOVE  LMB SHOOT", 4, Game1.VirtualHeight - 12, Palette.Paper, 1);
        }
    }

    private void TryFire(in PlayerIntent intent)
    {
        if (!intent.Fire || _fireCooldown > 0f)
            return;

        var originX = _player.X + Player.BodyWidth / 2f;
        var originY = _player.Y + Player.BodyHeight / 2f;
        var dx = intent.AimX - originX;
        var dy = intent.AimY - originY;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f)
            return;

        dx /= len;
        dy /= len;
        _projectiles.Add(new Projectile(
            originX,
            originY,
            dx * _weapon.ProjectileSpeed,
            dy * _weapon.ProjectileSpeed,
            _weapon.Damage,
            intent.PlayerId));
        _fireCooldown = _weapon.FireInterval;
    }

    private void UpdateProjectiles(float dt)
    {
        for (var i = _projectiles.Count - 1; i >= 0; i--)
        {
            var p = _projectiles[i];
            if (!p.Alive)
            {
                _projectiles.RemoveAt(i);
                continue;
            }

            p.Step(dt);

            if (p.X < 0 || p.Y < 0 || p.X > _map.PixelWidth || p.Y > _map.PixelHeight ||
                ProjectileHit.HitsTileSolid(_map, p))
            {
                p.Alive = false;
                _projectiles.RemoveAt(i);
                continue;
            }

            var hit = false;
            foreach (var npc in _npcs)
            {
                if (npc.IsDead)
                    continue;
                if (!ProjectileHit.HitsAabb(
                        p,
                        npc.PixelX(_map.TileSize),
                        npc.PixelY(_map.TileSize),
                        Npc.BodyWidth,
                        Npc.BodyHeight))
                    continue;

                npc.Health.Damage(p.Damage);
                hit = true;
                break;
            }

            if (hit)
            {
                p.Alive = false;
                _projectiles.RemoveAt(i);
            }
        }
    }

    private static Color NpcColor(string key) => Palette.Named(key);
}
