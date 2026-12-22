using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui;
using OpenSandbox2D.World;
using OpenSandbox2D.World.Critters;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Small animals on the map (content/data/critters.json): the farm chickens. They live here while the story says so
/// (<see cref="FlockFor"/>), move through the map's real collision, and draw Y-sorted with everyone else. E grabs one
/// in reach (into the bag); a player's bullet drops one on the ground.
/// </summary>
public sealed partial class WorldScene
{
    /// <summary>Feet-anchored body box of a critter, pixels.</summary>
    private const float CritterBodyW = 8f;
    private const float CritterBodyH = 5f;
    private const int CritterFrame = 16;

    private Flock? _flock;
    private bool _adhocFlock;
    private float _flockCheck;
    private float _cluckTimer = 1.5f;
    private readonly List<Feather> _feathers = new();
    private readonly Random _featherRng = new(91);

    /// <summary>The flock living on this map now (story decides), or null.</summary>
    public Func<FlockDef?>? FlockFor { get; set; }

    private sealed class Feather
    {
        public float X, Y, Z, Vx, Vy, Vz, Life;
        public string Color = "white";
    }

    private void UpdateCritters(float dt)
    {
        _flockCheck -= dt;
        if (_flockCheck <= 0f)
        {
            _flockCheck = 0.5f;
            var want = FlockFor?.Invoke();
            if (!_adhocFlock && _flock is not null && (want is null || !ReferenceEquals(want, _flock.Def)))
                _flock = null;
            if (_flock is null && want is not null)
            {
                _flock = new Flock(want, Environment.TickCount, CritterWalkable);
                _adhocFlock = false;
            }
        }

        UpdateFeathers(dt);
        _combat.System.SoftTargets.Clear();
        if (_flock is not { } flock || _cutscene is { Active: true })
            return;
        var (px, py) = CasingPlayerTile();
        var before = flock.Critters.Count(c => c.Mode == CritterMode.Flee);
        flock.Update(dt, px, py, _player.IsSprinting, CritterMove);
        var ts = _map.TileSize;
        foreach (var c in flock.Critters)
        {
            if (c.Alive)
                _combat.System.SoftTargets.Add(new SoftTarget(c.Id, c.X * ts - 5f, c.Y * ts - 6f, 10f, 7f));
        }

        // a scatter squawks; otherwise someone clucks now and then
        var fleeing = flock.Critters.Count(c => c.Mode == CritterMode.Flee);
        _cluckTimer -= dt;
        if (fleeing > before)
        {
            _sfx?.Play("chicken_squawk", 0.55f, (float)_featherRng.NextDouble() * 0.3f - 0.1f);
            _cluckTimer = MathF.Max(_cluckTimer, 0.8f);
        }
        else if (_cluckTimer <= 0f && flock.Left > 0)
        {
            _sfx?.Play("chicken_cluck", 0.35f, (float)_featherRng.NextDouble() * 0.4f - 0.2f);
            _cluckTimer = 1.2f + (float)_featherRng.NextDouble() * 2.8f;
        }
    }

    private bool CritterWalkable(float x, float y)
    {
        var tx = (int)MathF.Floor(x);
        var ty = (int)MathF.Floor(y);
        if (!_map.InBounds(tx, ty) || _map.IsBlocked(tx, ty))
            return false;
        var ts = _map.TileSize;
        var (wx, wy) = (x * ts, y * ts);
        return !_map.SolidBoxes.Any(b => wx >= b.X && wx < b.Right && wy >= b.Y && wy < b.Bottom);
    }

    /// <summary>Move a critter's feet by (dx, dy) tiles through the map's walls and solid props.</summary>
    private (float X, float Y) CritterMove(float x, float y, float dx, float dy)
    {
        var ts = _map.TileSize;
        var bx = x * ts - CritterBodyW / 2f;
        var by = y * ts - CritterBodyH;
        Collision.Move(_map, ref bx, ref by, CritterBodyW, CritterBodyH, dx * ts, dy * ts);
        return ((bx + CritterBodyW / 2f) / ts, (by + CritterBodyH) / ts);
    }

    private Critter? CritterInReach()
    {
        if (_flock is not { } flock)
            return null;
        var (px, py) = CasingPlayerTile();
        return flock.InReach(px, py);
    }

    private string? CritterPrompt() => CritterInReach() is not null ? _flock!.Def.PromptEn : null;

    /// <summary>E next to one: grab it. A full bag lets it go again.</summary>
    private bool TryCatchCritter()
    {
        if (_flock is not { } flock)
            return false;
        var (px, py) = CasingPlayerTile();
        if (flock.TryCatch(px, py) is not { } c)
            return false;
        var ts = _map.TileSize;
        Feathers(c.X * ts, c.Y * ts, 7, c.Variant);
        _sfx?.Play("chicken_squawk", 0.8f, 0.15f);
        if (_inventory.Give(flock.Def.ItemId, 1) > 0)
        {
            flock.Release(c);
            _events.Publish(new HudToast(flock.Def.EscapedEn, "ui_bag"));
            return true;
        }

        _sfx?.Play(WorldSfx.ItemPickup);
        _events.Publish(new HudToast(CritterTally(flock.Def, flock.Def.CaughtEn), _items.GetOrFallback(flock.Def.ItemId).Icon));
        _events.Publish(new CritterCaughtEvent(_player.PlayerId, flock.Def.ItemId));
        return true;
    }

    /// <summary>"Got one. (Chickens 2/3)": the count in the bag against the goal, while there is one to reach.</summary>
    private string CritterTally(FlockDef def, string line)
    {
        var have = _inventory.GetCount(def.ItemId);
        return def.Goal > 0 && have <= def.Goal ? $"{line} ({def.CounterEn} {have}/{def.Goal})" : line;
    }

    /// <summary>A player's bullet found one: feathers, and it drops where it stood.</summary>
    private void CritterShot(int id, float dirX, float dirY)
    {
        if (_flock is not { } flock || flock.Critters.FirstOrDefault(c => c.Id == id) is not { } c || !flock.Shoot(id))
            return;
        var ts = _map.TileSize;
        var (x, y) = (c.X * ts, c.Y * ts);
        Feathers(x, y, 14, c.Variant, dirX, dirY);
        _sfx?.Play("chicken_squawk", 0.7f, -0.25f);
        _pickups.Add(new WorldPickup(x - 3f, y - 4f, flock.Def.ItemId, 1, delay: 0.3f)
        {
            Vx = dirX * 30f,
            Vy = dirY * 30f,
            Vz = 40f
        });
    }

    private void Feathers(float x, float y, int n, string variant, float dirX = 0f, float dirY = 0f)
    {
        var colors = variant switch
        {
            "brown" => new[] { "umber", "sienna", "tan" },
            "speckled" => new[] { "ivory", "ash", "graphite" },
            "rooster" => new[] { "umber", "crimson", "emerald", "gold" },
            _ => new[] { "white", "ivory", "frost" }
        };
        for (var i = 0; i < n; i++)
        {
            var a = (float)_featherRng.NextDouble() * MathF.Tau;
            var sp = 14f + (float)_featherRng.NextDouble() * 26f;
            _feathers.Add(new Feather
            {
                X = x, Y = y - 2f, Z = 4f + (float)_featherRng.NextDouble() * 4f,
                Vx = MathF.Cos(a) * sp + dirX * 20f, Vy = MathF.Sin(a) * sp * 0.6f + dirY * 20f,
                Vz = 18f + (float)_featherRng.NextDouble() * 22f,
                Life = 1.1f + (float)_featherRng.NextDouble() * 0.8f,
                Color = colors[i % colors.Length]
            });
        }
    }

    private void UpdateFeathers(float dt)
    {
        for (var i = _feathers.Count - 1; i >= 0; i--)
        {
            var f = _feathers[i];
            f.Life -= dt;
            if (f.Life <= 0f)
            {
                _feathers.RemoveAt(i);
                continue;
            }

            f.Vz = MathF.Max(-9f, f.Vz - 70f * dt);                 // feathers fall slowly
            f.Z = MathF.Max(0f, f.Z + f.Vz * dt);
            var drag = MathF.Exp(-3.5f * dt);
            f.Vx *= drag;
            f.Vy *= drag;
            f.X += (f.Vx + MathF.Sin(f.Life * 9f) * 6f) * dt;      // and drift side to side
            f.Y += f.Vy * dt;
        }
    }

    private int CritterFrameIndex(Critter c)
    {
        if (c.Flap > 0f)
            return 6 + (int)(c.Anim * 16f) % 2;
        if (c.Mode == CritterMode.Winded)
            return 8;
        if (c.Moving && c.Mode == CritterMode.Flee)
            return 4 + (int)(c.Anim * 12f) % 2;
        if (c.Moving)
            return 2 + (int)(c.Anim * 6f) % 2;
        return c.Mode == CritterMode.Peck && (int)(c.Anim * 2.6f + c.Id) % 3 == 0 ? 1 : 0;
    }

    /// <summary>The flock and any loose feathers, into the Y-sorted pass.</summary>
    private void AddCritterDrawables(List<(float sortY, Action draw)> drawables, SpriteBatch sb)
    {
        var ts = _map.TileSize;
        if (_flock is { } flock)
        {
            foreach (var c in flock.Critters)
            {
                if (!c.Alive)
                    continue;
                var captured = c;
                drawables.Add((c.Y * ts, () => DrawCritter(sb, flock.Def, captured)));
            }
        }

        foreach (var f in _feathers)
        {
            var captured = f;
            drawables.Add((f.Y + 0.5f, () =>
            {
                var sx = PixelSnap.ToScreen(captured.X, _camera.X);
                var sy = PixelSnap.ToScreen(captured.Y - captured.Z, _camera.Y);
                var alpha = Math.Clamp(captured.Life * 2f, 0f, 1f);
                sb.Draw(_sprites.WhitePixel, new Rectangle(sx, sy, 2, 1), Palette.Named(captured.Color) * alpha);
            }));
        }
    }

    private void DrawCritter(SpriteBatch sb, FlockDef def, Critter c)
    {
        var sprite = c.Variant.Length > 0 ? $"{def.Sprite}_{c.Variant}" : def.Sprite;
        if (!_sprites.TryGet(sprite, out var tex))
            return;
        var ts = _map.TileSize;
        var fx = c.X * ts;
        var fy = c.Y * ts;
        var shadowX = PixelSnap.ToScreen(fx - 3f, _camera.X);
        var shadowY = PixelSnap.ToScreen(fy - 1f, _camera.Y);
        sb.Draw(_sprites.WhitePixel, new Rectangle(shadowX, shadowY, 7, 2), Palette.Named("soot") * 0.32f);
        var frame = CritterFrameIndex(c);
        var src = new Rectangle(frame * CritterFrame, 0, CritterFrame, CritterFrame);
        var x = PixelSnap.ToScreen(fx - CritterFrame / 2f, _camera.X);
        var y = PixelSnap.ToScreen(fy - CritterFrame + 1f, _camera.Y);
        sb.Draw(tex, new Rectangle(x, y, CritterFrame, CritterFrame), src, Color.White, 0f, Vector2.Zero,
            c.FacingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }
}
