using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Seasons;

/// <summary>
/// Lightweight ambient seasonal decor particles for outdoor maps:
/// gentle drifting cherry/apple blossom petals in Spring, and fluttering falling orange/red/gold leaves in Fall.
/// (Not weather — no rain or snow precipitation.) Uses only <see cref="Palette"/> colors.
/// </summary>
public sealed class SeasonAmbientParticles
{
    private struct Leaf
    {
        public float X;
        public float Y;
        public float Z;
        public float Vx;
        public float Vy;
        public float Vz;
        public float Phase;
        public float Life;
        public float MaxLife;
        public Color Color;
        public Color AltColor;
        public byte Size;
    }

    private const int Capacity = 64;
    private readonly Leaf[] _items = new Leaf[Capacity];
    private int _count;
    private float _spawnAcc;
    private readonly List<Vector2> _treeAnchors = new();
    private Random _rng = new(42);
    private Season _season = Season.Summer;

    public int Count => _count;

    public void BindMap(TileMap map, Season season)
    {
        _season = season;
        _count = 0;
        _spawnAcc = 0f;
        _treeAnchors.Clear();
        _rng = new Random((int)(StableHash.Of(map.Id) ^ (uint)((int)season * 7919)));

        if (!SeasonArt.IsOutdoorMap(map.Id))
            return;

        foreach (var obj in map.Objects)
        {
            var id = obj.PropId;
            if (id.Equals("tree_oak", StringComparison.OrdinalIgnoreCase) ||
                id.Equals("tree_linden_b", StringComparison.OrdinalIgnoreCase) ||
                id.Equals("tree_birch", StringComparison.OrdinalIgnoreCase) ||
                id.Equals("tree_birch_b", StringComparison.OrdinalIgnoreCase) ||
                id.Equals("tree_poplar", StringComparison.OrdinalIgnoreCase))
            {
                _treeAnchors.Add(new Vector2(obj.X, obj.Y));
            }
        }
    }

    /// <summary>Pre-populates particles across the current viewport (used on season switch or screenshot harness).</summary>
    public void SeedView(float camX, float camY, int viewW, int viewH, Season season, bool isOutdoor)
    {
        _season = season;
        _count = 0;
        if (!isOutdoor || (season != Season.Spring && season != Season.Fall))
            return;

        var target = season == Season.Fall ? 32 : 20;
        for (var i = 0; i < target; i++)
            SpawnOne(camX, camY, viewW, viewH, randomProgress: true);
    }

    public void Update(float dt, float camX, float camY, int viewW, int viewH, Season season, bool isOutdoor, float windX = 0f, float windY = 0f)
    {
        if (season != _season)
        {
            _season = season;
            _count = 0;
            if (isOutdoor && (season == Season.Spring || season == Season.Fall))
                SeedView(camX, camY, viewW, viewH, season, isOutdoor);
        }

        if (!isOutdoor || (season != Season.Spring && season != Season.Fall))
        {
            _count = 0;
            return;
        }

        var spawnRate = season == Season.Fall ? 7.5f : 4.5f;
        _spawnAcc += dt * spawnRate;
        while (_spawnAcc >= 1f && _count < Capacity)
        {
            _spawnAcc -= 1f;
            SpawnOne(camX, camY, viewW, viewH, randomProgress: false);
        }

        for (var i = _count - 1; i >= 0; i--)
        {
            ref var p = ref _items[i];
            p.Life -= dt;
            if (p.Life <= 0f)
            {
                _items[i] = _items[--_count];
                continue;
            }

            p.Phase += dt * (season == Season.Fall ? 3.2f : 2.6f);
            var sway = MathF.Sin(p.Phase) * (season == Season.Fall ? 14f : 10f);
            p.X += (p.Vx + sway + windX * 26f) * dt;
            p.Y += (p.Vy + windY * 10f) * dt;
            p.Z += p.Vz * dt;
            if (p.Z <= 0f)
            {
                p.Z = 0f;
                p.Vx *= 0.2f;
                p.Vy *= 0.2f;
                p.Vz = 0f;
                if (p.Life > 0.6f)
                    p.Life = 0.6f;
            }
        }
    }

    public void Draw(SpriteBatch sb, Texture2D whitePixel, float camX, float camY)
    {
        if (_count == 0)
            return;

        for (var i = 0; i < _count; i++)
        {
            ref readonly var p = ref _items[i];
            var sx = PixelSnap.ToScreen(p.X, camX);
            var sy = PixelSnap.ToScreen(p.Y - p.Z, camY);
            if (sx < -4 || sy < -4 || sx > Game1.VirtualWidth + 4 || sy > Game1.VirtualHeight + 4)
                continue;

            var fade = p.Life < 0.45f ? Math.Clamp(p.Life / 0.45f, 0f, 1f) : 1f;
            var flip = MathF.Sin(p.Phase * 1.4f) > 0f;
            var col = (flip ? p.Color : p.AltColor) * fade;
            if (p.Size >= 2)
            {
                sb.Draw(whitePixel, new Rectangle(sx, sy, 2, 1), col);
                sb.Draw(whitePixel, new Rectangle(sx + (flip ? 1 : 0), sy + 1, 1, 1), col);
            }
            else
            {
                sb.Draw(whitePixel, new Rectangle(sx, sy, 1, 1), col);
            }
        }
    }

    private void SpawnOne(float camX, float camY, int viewW, int viewH, bool randomProgress)
    {
        if (_count >= Capacity)
            return;

        // Prefer spawning from a deciduous tree canopy currently near the viewport
        float x, y, z;
        var fromTree = false;
        if (_treeAnchors.Count > 0 && _rng.NextDouble() < 0.72)
        {
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var tree = _treeAnchors[_rng.Next(_treeAnchors.Count)];
                if (tree.X >= camX - 40 && tree.X <= camX + viewW + 40 &&
                    tree.Y >= camY - 20 && tree.Y <= camY + viewH + 60)
                {
                    x = tree.X + ((float)_rng.NextDouble() - 0.5f) * 30f;
                    y = tree.Y + ((float)_rng.NextDouble() - 0.5f) * 10f;
                    z = 22f + (float)_rng.NextDouble() * 24f;
                    fromTree = true;
                    goto Ready;
                }
            }
        }

        x = camX + (float)_rng.NextDouble() * viewW;
        y = camY + (float)_rng.NextDouble() * viewH;
        z = 24f + (float)_rng.NextDouble() * 34f;

        Ready:
        var pal = SeasonPalette.Current;
        Color c1, c2;
        byte size;
        if (_season == Season.Spring)
        {
            c1 = pal.SpringBlossom[3 + _rng.Next(3)]; // pinklight, silk, white
            c2 = pal.SpringBlossom[2 + _rng.Next(2)];
            size = _rng.NextDouble() < 0.55 ? (byte)1 : (byte)2;
        }
        else
        {
            var idx = _rng.Next(pal.FallGroundLeaves.Length);
            c1 = pal.FallGroundLeaves[idx];
            c2 = pal.FallGroundLeaves[(idx + 2) % pal.FallGroundLeaves.Length];
            size = _rng.NextDouble() < 0.75 ? (byte)2 : (byte)1;
        }

        var maxLife = 3.2f + (float)_rng.NextDouble() * 2.4f;
        var p = new Leaf
        {
            X = x,
            Y = y,
            Z = z,
            Vx = (_season == Season.Fall ? 8f : 11f) + (float)_rng.NextDouble() * 8f,
            Vy = 2f + (float)_rng.NextDouble() * 4f,
            Vz = -(_season == Season.Fall ? 10f : 7f) - (float)_rng.NextDouble() * 5f,
            Phase = (float)_rng.NextDouble() * MathF.Tau,
            Life = maxLife,
            MaxLife = maxLife,
            Color = c1,
            AltColor = c2,
            Size = size
        };

        if (randomProgress)
        {
            var elapsed = (float)_rng.NextDouble() * (fromTree ? 1.8f : 2.2f);
            p.X += p.Vx * elapsed;
            p.Y += p.Vy * elapsed;
            p.Z = MathF.Max(2f, p.Z + p.Vz * elapsed);
            p.Life = MathF.Max(0.8f, p.Life - elapsed);
            p.Phase += elapsed * 3f;
        }

        _items[_count++] = p;
    }
}
