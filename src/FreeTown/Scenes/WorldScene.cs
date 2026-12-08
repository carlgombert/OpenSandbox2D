using FreeTown.Combat;
using FreeTown.Core;
using FreeTown.Economy;
using FreeTown.Entities;
using FreeTown.Rendering;
using FreeTown.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FreeTown.Scenes;

public sealed class WorldScene : IScene
{
    private static readonly string[] SlotIds = { "pistol", "shotgun", "rifle" };

    private readonly SpriteFactory _sprites;
    private readonly PixelFont _font;
    private readonly TileMap _map;
    private readonly EventBus _events;
    private readonly Inventory _inventory;
    private readonly List<Npc> _npcs;
    private readonly Player _player;
    private readonly Camera _camera = new();
    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private readonly List<Projectile> _projectiles = new();
    private readonly List<WorldPickup> _pickups = new();
    private readonly Random _spreadRng = new(7);
    private Weapon _weapon;
    private float _fireCooldown;
    private bool _onDoor;
    private Npc? _nearbyNpc;
    private readonly float _spawnX;
    private readonly float _spawnY;

    public string Name => $"World:{_map.Id}";
    public Player Player => _player;
    public Camera Camera => _camera;
    public string EquippedWeaponId => _weapon.Id;
    public Point PlayerTile => new(_player.TileX(_map.TileSize), _player.TileY(_map.TileSize));

    public WorldScene(
        SpriteFactory sprites,
        PixelFont font,
        TileMap map,
        EventBus events,
        IReadOnlyList<Npc> npcs,
        IReadOnlyDictionary<string, Weapon> weapons,
        Inventory inventory,
        int? spawnTileX = null,
        int? spawnTileY = null)
    {
        _sprites = sprites;
        _font = font;
        _map = map;
        _events = events;
        _inventory = inventory;
        _weapons = weapons;
        _weapon = weapons["pistol"];

        var onMap = npcs.Where(n => n.MapId == map.Id).ToList();
        _npcs = map.Id == "town_center"
            ? NpcCatalog.SpawnStressCrowd(map, onMap, targetCount: 30, map.TileSize)
            : onMap;

        var sx = spawnTileX ?? map.SpawnX;
        var sy = spawnTileY ?? map.SpawnY;
        _spawnX = sx * map.TileSize + (map.TileSize - Player.BodyWidth) / 2f;
        _spawnY = sy * map.TileSize + (map.TileSize - Player.BodyHeight) / 2f;
        _player = new Player(0, _spawnX, _spawnY);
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

        SelectWeapon(input.LocalPlayer.WeaponSlot);
        _player.Update(_map, input.LocalPlayer, dt);
        _camera.Follow(
            _player.X + Player.BodyWidth / 2f,
            _player.Y + Player.BodyHeight / 2f,
            Game1.VirtualWidth,
            Game1.VirtualHeight,
            _map.PixelWidth,
            _map.PixelHeight);

        var playerCx = _player.X + Player.BodyWidth / 2f;
        var playerCy = _player.Y + Player.BodyHeight / 2f;

        if (TryFire(input.LocalPlayer))
            NpcPanic.AlertNearby(_npcs, playerCx, playerCy);

        UpdatePanic(dt, playerCx, playerCy);
        UpdateProjectiles(dt);
        CollectPickups();

        if (_player.Health.IsDead)
            RespawnPlayer();

        var tile = PlayerTile;
        _onDoor = _map.TryGetDoor(tile.X, tile.Y, out var door);
        _nearbyNpc = _npcs.FirstOrDefault(n => n.IsAdjacentTo(tile.X, tile.Y, _map.TileSize));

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

        foreach (var pickup in _pickups)
        {
            if (!pickup.Alive)
                continue;
            var ux = (int)(pickup.X - _camera.X);
            var uy = (int)(pickup.Y - _camera.Y);
            spriteBatch.Draw(pixel, new Rectangle(ux, uy, 6, 6), Palette.Gold);
        }

        foreach (var npc in _npcs)
        {
            if (npc.IsDead)
                continue;
            var nx = (int)(npc.X - _camera.X);
            var ny = (int)(npc.Y - _camera.Y);
            spriteBatch.Draw(pixel, new Rectangle(nx, ny, 12, 16), Palette.Named(npc.ColorKey));
        }

        foreach (var p in _projectiles)
        {
            if (!p.Alive)
                continue;
            var bx = (int)(p.X - _camera.X - 1);
            var by = (int)(p.Y - _camera.Y - 1);
            var color = p.OwnerPlayerId < 0 ? Palette.Danger : Palette.Gold;
            spriteBatch.Draw(pixel, new Rectangle(bx, by, 3, 3), color);
        }

        var px = (int)(_player.X - _camera.X);
        var py = (int)(_player.Y - _camera.Y);
        spriteBatch.Draw(
            pixel,
            new Rectangle(px, py, (int)Player.BodyWidth, (int)Player.BodyHeight),
            Palette.Gold);

        var hud = $"HP:{_player.Health.Current}  {_weapon.Id.ToUpperInvariant()}  1/2/3";
        _font.Draw(spriteBatch, hud, 4, 4, Palette.Paper, 1);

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

    private void SelectWeapon(int slot)
    {
        if (slot < 1 || slot > SlotIds.Length)
            return;
        var id = SlotIds[slot - 1];
        if (_weapons.TryGetValue(id, out var weapon))
            _weapon = weapon;
    }

    private bool TryFire(in PlayerIntent intent)
    {
        if (!intent.Fire || _fireCooldown > 0f)
            return false;

        var originX = _player.X + Player.BodyWidth / 2f;
        var originY = _player.Y + Player.BodyHeight / 2f;
        var dx = intent.AimX - originX;
        var dy = intent.AimY - originY;
        var len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f)
            return false;

        dx /= len;
        dy /= len;
        var baseAngle = MathF.Atan2(dy, dx);

        for (var i = 0; i < _weapon.PelletCount; i++)
        {
            var angle = baseAngle;
            if (_weapon.Spread > 0f)
                angle += ((float)_spreadRng.NextDouble() * 2f - 1f) * _weapon.Spread;

            _projectiles.Add(new Projectile(
                originX,
                originY,
                MathF.Cos(angle) * _weapon.ProjectileSpeed,
                MathF.Sin(angle) * _weapon.ProjectileSpeed,
                _weapon.Damage,
                intent.PlayerId));
        }

        _fireCooldown = _weapon.FireInterval;
        return true;
    }

    private void UpdatePanic(float dt, float playerCx, float playerCy)
    {
        foreach (var npc in _npcs)
        {
            if (npc.IsDead)
                continue;

            NpcPanic.UpdateFlee(npc, playerCx, playerCy, _map, dt);
            if (NpcPanic.TryFightShot(npc, playerCx, playerCy, dt, out var shot) && shot is not null)
                _projectiles.Add(shot);
        }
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
                _projectiles.RemoveAt(i);
                continue;
            }

            if (p.OwnerPlayerId >= 0)
            {
                if (HitNpcs(p))
                {
                    _projectiles.RemoveAt(i);
                    continue;
                }
            }
            else if (ProjectileHit.HitsAabb(p, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight))
            {
                _player.Health.Damage(p.Damage);
                _projectiles.RemoveAt(i);
            }
        }
    }

    private bool HitNpcs(Projectile p)
    {
        foreach (var npc in _npcs)
        {
            if (npc.IsDead)
                continue;
            if (!ProjectileHit.HitsAabb(p, npc.X, npc.Y, Npc.BodyWidth, Npc.BodyHeight))
                continue;

            var wasAlive = !npc.IsDead;
            npc.Health.Damage(p.Damage);
            NpcPanic.AlertNearby(_npcs, npc.X + Npc.BodyWidth / 2f, npc.Y + Npc.BodyHeight / 2f);
            if (wasAlive && npc.IsDead)
            {
                _pickups.Add(new WorldPickup(
                    npc.X + Npc.BodyWidth / 2f - 3f,
                    npc.Y + Npc.BodyHeight / 2f - 3f,
                    "coin"));
            }

            return true;
        }

        return false;
    }

    private void CollectPickups()
    {
        for (var i = _pickups.Count - 1; i >= 0; i--)
        {
            var pickup = _pickups[i];
            if (!pickup.Alive)
            {
                _pickups.RemoveAt(i);
                continue;
            }

            if (!OverlapsPlayer(pickup))
                continue;

            _inventory.Give(pickup.ItemId);
            pickup.Alive = false;
            _pickups.RemoveAt(i);
        }
    }

    private bool OverlapsPlayer(WorldPickup pickup)
    {
        var px = pickup.X;
        var py = pickup.Y;
        return px < _player.X + Player.BodyWidth &&
               px + 6 > _player.X &&
               py < _player.Y + Player.BodyHeight &&
               py + 6 > _player.Y;
    }

    private void RespawnPlayer()
    {
        _player.SetPosition(_spawnX, _spawnY);
        _player.Health.ReviveFull();
    }
}
