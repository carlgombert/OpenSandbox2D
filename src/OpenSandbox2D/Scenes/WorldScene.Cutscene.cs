using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Cutscene;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

public sealed partial class WorldScene
{
    private CutsceneRunner? _cutscene;
    private readonly List<CutsceneSmokePuff> _cutsceneSmoke = new();
    private readonly Random _smokeRng = new(640);
    private float _smokeAccum;
    private readonly Dictionary<string, (float Time, int Frame)> _actorAnim = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FootstepTracker> _actorFootsteps = new(StringComparer.OrdinalIgnoreCase);

    private struct CutsceneSmokePuff
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Age;
        public float MaxAge;
        public float StartSize;
        public float EndSize;
    }

    public bool IsCutsceneActive => _cutscene is { Active: true };

    /// <summary>A cutscene actor is standing in for this NPC, so the real one is not drawn.</summary>
    private bool IsPlayedByActor(string npcId)
    {
        if (_cutscene is not { Active: true })
            return false;
        npcId = WalkRealId(npcId);
        foreach (var actor in _cutscene.Actors)
        {
            if (string.Equals(actor.NpcId, npcId, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public void BindCutscene(CutsceneRunner? runner)
    {
        _cutscene = runner;
        _cutsceneSmoke.Clear();
        _actorAnim.Clear();
        _actorFootsteps.Clear();
        _smokeAccum = 0f;
        if (runner is { Active: true, HasCameraOverride: true })
            SyncCutsceneCamera();
        // A scene that staged a fight's people as actors hands over to the real fight on this same frame.
        if (runner is null)
        {
            UnstickPlayer();
            SyncEncounter();
        }
    }

    /// <summary>
    /// Moves the player to the nearest clear spot if a cutscene (or anything else) left their body overlapping
    /// a wall or a prop, or outside the map. Returns true if the player was moved.
    /// </summary>
    public bool UnstickPlayer()
    {
        if (Collision.FindFreeSpot(_map, _player.X, _player.Y, Player.BodyWidth, Player.BodyHeight) is not { } spot ||
            (spot.X == _player.X && spot.Y == _player.Y))
            return false;
        _player.SetPosition(spot.X, spot.Y);
        FollowCamera();
        return true;
    }

    /// <summary>"Get Unstuck" from the pause menu: back to where you came into this map, clear of anything solid.</summary>
    public void RespawnPlayerAtEntry()
    {
        _player.SetPosition(_spawnX, _spawnY);
        UnstickPlayer();
        _footsteps.Reset();
        FollowCamera();
    }

    // Inverse of ApplyCutscenePlayerMove / ApplyCutsceneNpcMove: tile (x, y) means "standing centred in that tile".
    public (float X, float Y) GetPlayerTilePosition() =>
        ((_player.X - (_map.TileSize - Player.BodyWidth) / 2f) / _map.TileSize,
            (_player.Y - (_map.TileSize - Player.BodyHeight) / 2f) / _map.TileSize);

    public (float X, float Y)? GetNpcTilePosition(string npcId)
    {
        var npc = _npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.OrdinalIgnoreCase));
        if (npc is null)
            return null;
        return ((npc.X - (_map.TileSize - Npc.BodyWidth) / 2f) / _map.TileSize,
            (npc.Y - (_map.TileSize - Npc.BodyHeight) / 2f) / _map.TileSize);
    }

    public void ApplyCutscenePlayerMove(float tileX, float tileY, string? facing, bool moving, float dt)
    {
        var ts = _map.TileSize;
        var px = tileX * ts + (ts - Player.BodyWidth) / 2f;
        var py = tileY * ts + (ts - Player.BodyHeight) / 2f;
        _player.SetCutscenePose(px, py, ParseCutsceneFacing(facing, _player.Facing), moving, dt);
        if (moving)
            PlayFootstep();
        if (_cutscene is not { HasCameraOverride: true })
            FollowCamera();
    }

    public void ApplyCutsceneNpcMove(string npcId, float tileX, float tileY, string? facing, bool moving, float dt)
    {
        var npc = _npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.OrdinalIgnoreCase));
        if (npc is null || npc.IsDead)
            return;

        var ts = _map.TileSize;
        npc.X = tileX * ts + (ts - Npc.BodyWidth) / 2f;
        npc.Y = tileY * ts + (ts - Npc.BodyHeight) / 2f;
        npc.Facing = ParseCutsceneFacing(facing, npc.Facing);
        npc.IsMoving = moving;
        npc.ResetVelocity();
        // Walk back to the schedule spot once the cutscene lets go (the brain only re-paths on request).
        NpcAi.NpcMover.ClearPath(npc);
        npc.NeedsRepath = true;
        var anim = npc.AnimTime;
        var frame = npc.AnimFrame;
        WalkAnim.Step(moving, dt, ref anim, ref frame);
        npc.AnimTime = anim;
        npc.AnimFrame = frame;
    }

    /// <summary>Seconds left in which a scripted shot's body is still flying and the camera still feels it.</summary>
    private float _cutsceneShotTime;

    private Npc? FindSceneNpc(string npcId) =>
        _npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.OrdinalIgnoreCase));

    /// <summary><c>npc_gun</c>: draw or holster an armed NPC's gun, pointed at another NPC or a tile.</summary>
    public void ApplyCutsceneNpcGun(string npcId, bool drawn, string? aimNpc, float? aimTileX, float? aimTileY)
    {
        if (FindSceneNpc(npcId) is not { IsDead: false } npc)
            return;
        npc.WeaponHolstered = !drawn;
        if (!drawn)
        {
            npc.AimTargetX = npc.AimTargetY = null;
            return;
        }

        npc.Alerted = true;
        var ts = _map.TileSize;
        if (aimNpc is not null && FindSceneNpc(aimNpc) is { } target)
        {
            npc.AimTargetX = target.X + Npc.BodyWidth / 2f;
            npc.AimTargetY = target.Y + Npc.BodyHeight;
        }
        else if (aimTileX is { } tx && aimTileY is { } ty)
        {
            npc.AimTargetX = (tx + 0.5f) * ts;
            npc.AimTargetY = (ty + 0.5f) * ts;
        }

        if (npc.AimTargetX is { } ax && npc.AimTargetY is { } ay)
            npc.Facing = FacingToward(ax - (npc.X + Npc.BodyWidth / 2f), ay - (npc.Y + Npc.BodyHeight));
    }

    /// <summary><c>shoot</c>: the scripted kill. The shooter's gun comes up at the target and the target dies.</summary>
    public void ApplyCutsceneShot(string fromNpc, string targetNpc, string? weaponId, string zone)
    {
        if (FindSceneNpc(fromNpc) is not { IsDead: false } shooter || FindSceneNpc(targetNpc) is not { IsDead: false } target)
            return;
        ApplyCutsceneNpcGun(fromNpc, true, targetNpc, null, null);
        var weapon = weaponId ?? shooter.CombatConfig?.WeaponId ?? _combat.Config.NpcWeapon;
        var hit = Enum.TryParse<HitZone>(zone, ignoreCase: true, out var z) ? z : HitZone.Head;
        if (_combat.Execute(shooter, target, weapon, hit))
            _cutsceneShotTime = 3f;
    }

    private static Facing FacingToward(float dx, float dy) =>
        MathF.Abs(dx) > MathF.Abs(dy) ? (dx < 0f ? Facing.West : Facing.East) : (dy < 0f ? Facing.North : Facing.South);

    public void UpdateCutsceneVisuals(float dt)
    {
        if (_cutscene is not { Active: true })
        {
            _cutsceneSmoke.Clear();
            _cutsceneShotTime = 0f;
            return;
        }

        _combat.StepCutscene(dt, _player, _npcs, _cutsceneShotTime > 0f);
        _cutsceneShotTime = MathF.Max(0f, _cutsceneShotTime - dt);

        if (_cutscene.HasCameraOverride)
            SyncCutsceneCamera();

        UpdateCutsceneSmoke(dt);
        UpdateActorAnim(dt);
    }

    private void UpdateActorAnim(float dt)
    {
        if (_cutscene is null)
            return;
        foreach (var actor in _cutscene.Actors)
        {
            var (time, frame) = _actorAnim.TryGetValue(actor.ActorId, out var a) ? a : (0f, 0);
            WalkAnim.Step(actor.Moving, dt, ref time, ref frame);
            _actorAnim[actor.ActorId] = (time, frame);

            if (_sfx is not null)
            {
                if (!_actorFootsteps.TryGetValue(actor.ActorId, out var tracker))
                {
                    tracker = new FootstepTracker();
                    _actorFootsteps[actor.ActorId] = tracker;
                }

                var tx = (int)MathF.Floor(actor.TileX + 0.5f);
                var ty = (int)MathF.Floor(actor.TileY + 0.5f);
                string? key = _map.InBounds(tx, ty) ? TileColors.KeyForId(_map.TileAt(tx, ty)) : null;
                if (tracker.Update(actor.Moving, frame, key, onRug: false) is { } step)
                    _sfx.Play(step.SfxId, step.Volume * 0.7f, pitch: step.Pitch, pan: PanForWorldX(actor.TileX * _map.TileSize));
            }
        }
    }

    private (float X, float Y) ActorWorldPos(CutsceneActorState actor)
    {
        var ts = _map.TileSize;
        return (actor.TileX * ts + (ts - Npc.BodyWidth) / 2f, actor.TileY * ts + (ts - Npc.BodyHeight) / 2f);
    }

    private void DrawCutsceneActorShadows(SpriteBatch spriteBatch, Color tint)
    {
        if (_cutscene is not { Active: true })
            return;
        foreach (var actor in _cutscene.Actors)
        {
            var (x, y) = ActorWorldPos(actor);
            DrawActorBlob(spriteBatch, x, y, Npc.BodyWidth, Npc.BodyHeight, tint);
        }
    }

    private void AddCutsceneActorDrawables(List<(float sortY, Action draw)> drawables, SpriteBatch spriteBatch)
    {
        if (_cutscene is not { Active: true })
            return;
        foreach (var actor in _cutscene.Actors)
        {
            var captured = actor;
            var (x, y) = ActorWorldPos(actor);
            var frame = _actorAnim.TryGetValue(actor.ActorId, out var a) ? a.Frame : 0;
            drawables.Add((y + Npc.BodyHeight, () => DrawBody(
                spriteBatch,
                captured.SpriteId,
                x,
                y,
                Npc.BodyWidth,
                Npc.BodyHeight,
                ParseCutsceneFacing(captured.Facing, Facing.South),
                frame)));
        }
    }

    private void SyncCutsceneCamera()
    {
        if (_cutscene is null)
            return;
        var ts = _map.TileSize;
        _camera.CenterOn(
            _cutscene.CameraTileX * ts,
            _cutscene.CameraTileY * ts,
            Game1.VirtualWidth,
            Game1.VirtualHeight,
            _map.PixelWidth,
            _map.PixelHeight);
        var (sx, sy) = _cutscene.ShakeOffset();
        if (sx != 0f || sy != 0f)
            _camera.SetTopLeft(_camera.X + sx, _camera.Y + sy);
    }

    private void UpdateCutsceneSmoke(float dt)
    {
        var ts = _map.TileSize;
        for (var i = _cutsceneSmoke.Count - 1; i >= 0; i--)
        {
            var p = _cutsceneSmoke[i];
            p.Age += dt;
            if (p.Age >= p.MaxAge)
            {
                _cutsceneSmoke.RemoveAt(i);
                continue;
            }

            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Vx *= MathF.Max(0f, 1f - dt * 1.4f);
            p.Vy -= 4f * dt;
            _cutsceneSmoke[i] = p;
        }

        if (_cutscene is null)
            return;

        foreach (var prop in _cutscene.Props)
        {
            if (!prop.EmitSmoke)
                continue;

            var speed = prop.SpeedTilesPerSec;
            var interval = speed > 1.5f ? 0.045f : 0.24f;
            _smokeAccum += dt;
            while (_smokeAccum >= interval)
            {
                _smokeAccum -= interval;
                var sx = prop.TileX * ts + prop.SmokeOffsetX + ((float)_smokeRng.NextDouble() - 0.5f) * 3f;
                var sy = prop.TileY * ts + prop.SmokeOffsetY;
                var trailVx = -prop.VelocityX * ts * 0.12f + ((float)_smokeRng.NextDouble() - 0.5f) * 8f;
                var riseVy = -(14f + (float)_smokeRng.NextDouble() * 10f);
                _cutsceneSmoke.Add(new CutsceneSmokePuff
                {
                    X = sx,
                    Y = sy,
                    Vx = trailVx,
                    Vy = riseVy,
                    Age = 0f,
                    MaxAge = speed > 1.5f ? 1.15f : 1.5f,
                    StartSize = 3f,
                    EndSize = speed > 1.5f ? 11f : 8f
                });
            }
        }
    }

    private void DrawCutsceneShadows(SpriteBatch spriteBatch, Color tint)
    {
        if (_cutscene is not { Active: true } || _cutscene.Props.Count == 0)
            return;

        var ts = _map.TileSize;
        var pixel = _sprites.WhitePixel;
        foreach (var prop in _cutscene.Props)
        {
            // held things (a rod, a gun being handed over) float at hand height: no ground shadow
            if (prop.SpriteId.StartsWith("cut_fishing_rod", StringComparison.OrdinalIgnoreCase) ||
                prop.SpriteId.StartsWith("gun_", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!_sprites.TryGet(prop.SpriteId, out var tex))
                continue;
            var wx = prop.TileX * ts - tex.Width / 2f + 4f;
            var wy = prop.TileY * ts - 3f;
            var sx = PixelSnap.ToScreen(wx, _camera.X);
            var sy = PixelSnap.ToScreen(wy, _camera.Y);
            spriteBatch.Draw(pixel, new Rectangle(sx, sy, Math.Max(8, tex.Width - 8), 6), tint);
        }
    }

    private void AddCutsceneDrawables(List<(float sortY, Action draw)> drawables, SpriteBatch spriteBatch)
    {
        if (_cutscene is not { Active: true } || _cutscene.Props.Count == 0)
            return;

        var ts = _map.TileSize;
        foreach (var prop in _cutscene.Props)
        {
            var captured = prop;
            var sortY = captured.TileY * ts + captured.SortOffsetY;
            drawables.Add((sortY, () =>
            {
                if (!_sprites.TryGet(captured.SpriteId, out var tex))
                    return;
                var drawX = PixelSnap.ToScreen(captured.TileX * ts - tex.Width / 2f, _camera.X);
                var drawY = PixelSnap.ToScreen(captured.TileY * ts - tex.Height, _camera.Y);
                var fx = captured.FlipX ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                spriteBatch.Draw(
                    tex,
                    new Rectangle(drawX, drawY, tex.Width, tex.Height),
                    null,
                    Color.White,
                    0f,
                    Vector2.Zero,
                    fx,
                    0f);
            }));
        }
    }

    private void DrawCutsceneSmoke(SpriteBatch spriteBatch)
    {
        if (_cutsceneSmoke.Count == 0)
            return;

        var pixel = _sprites.WhitePixel;
        var darkSmoke = Palette.Named("graphite");
        var midSmoke = Palette.Slate;
        var lightSmoke = Palette.Fog;

        foreach (var p in _cutsceneSmoke)
        {
            var u = Math.Clamp(p.Age / p.MaxAge, 0f, 1f);
            var size = Math.Max(2, (int)MathF.Round(p.StartSize + (p.EndSize - p.StartSize) * u));
            var alpha = (1f - u) * 0.65f;
            var col = u < 0.25f ? darkSmoke : (u < 0.65f ? midSmoke : lightSmoke);
            var sx = PixelSnap.ToScreen(p.X - size / 2f, _camera.X);
            var sy = PixelSnap.ToScreen(p.Y - size / 2f, _camera.Y);
            // Rounded pixel puff (cross + core)
            spriteBatch.Draw(pixel, new Rectangle(sx + 1, sy, Math.Max(1, size - 2), size), col * alpha);
            spriteBatch.Draw(pixel, new Rectangle(sx, sy + 1, size, Math.Max(1, size - 2)), col * alpha);
        }
    }

    private void DrawCutsceneGlow(SpriteBatch spriteBatch)
    {
        if (_cutscene is not { Active: true } || _cutscene.Props.Count == 0)
            return;

        var ts = _map.TileSize;
        var pixel = _sprites.WhitePixel;
        var lamp = Palette.Named("lamplight");
        var amber = Palette.Named("amber");

        foreach (var prop in _cutscene.Props)
        {
            if (prop.HeadlightDir == 0 || !_sprites.TryGet(prop.SpriteId, out var tex))
                continue;

            var dir = prop.HeadlightDir > 0 ? 1 : -1;
            var noseX = prop.TileX * ts + dir * (tex.Width / 2f - 4f);
            var noseY = prop.TileY * ts - 11f;
            var sx = PixelSnap.ToScreen(noseX, _camera.X);
            var sy = PixelSnap.ToScreen(noseY, _camera.Y);

            // Warm conical diesel headlight beam stretching ahead along the track.
            const int slices = 14;
            for (var i = 0; i < slices; i++)
            {
                var stepW = 5;
                var halfH = 2 + i;
                var bx = dir > 0 ? sx + i * stepW : sx - (i + 1) * stepW;
                var alpha = (1f - i / (float)slices) * 0.24f;
                spriteBatch.Draw(pixel, new Rectangle(bx, sy - halfH, stepW, halfH * 2), lamp * alpha);
            }

            // Bright bulb core
            spriteBatch.Draw(pixel, new Rectangle(sx - 1, sy - 2, 3, 4), amber * 0.65f);
            spriteBatch.Draw(pixel, new Rectangle(sx, sy - 1, 2, 2), Palette.White * 0.9f);
        }
    }

    private IReadOnlyList<LightDef> CollectCutsceneLights()
    {
        if (_cutscene is not { Active: true } || _cutscene.Props.Count == 0)
            return Array.Empty<LightDef>();

        var ts = _map.TileSize;
        var lights = new List<LightDef>();
        foreach (var prop in _cutscene.Props)
        {
            if (!_sprites.TryGet(prop.SpriteId, out var tex))
                continue;

            var cx = prop.TileX * ts;
            var cy = prop.TileY * ts - tex.Height * 0.45f;

            // Warm interior window spill onto the nearby ballast & platform for train cars at dusk/night.
            if (prop.SpriteId.StartsWith("train_", StringComparison.OrdinalIgnoreCase))
                lights.Add(new LightDef(cx, cy, radius: 56f, colorR: 1.0f, colorG: 0.78f, colorB: 0.45f, intensity: 0.55f, nightOnly: true));

            if (prop.HeadlightDir != 0)
            {
                var dir = prop.HeadlightDir > 0 ? 1f : -1f;
                var hx = cx + dir * (tex.Width * 0.5f + 26f);
                var hy = prop.TileY * ts - 10f;
                lights.Add(new LightDef(hx, hy, radius: 74f, colorR: 1.0f, colorG: 0.9f, colorB: 0.65f, intensity: 0.9f, nightOnly: true));
            }
        }

        return lights;
    }

    private static Facing ParseCutsceneFacing(string? raw, Facing fallback) => (raw ?? "").ToLowerInvariant() switch
    {
        "north" or "up" => Facing.North,
        "south" or "down" => Facing.South,
        "east" or "right" => Facing.East,
        "west" or "left" => Facing.West,
        _ => fallback
    };
}
