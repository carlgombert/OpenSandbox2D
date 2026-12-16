namespace OpenSandbox2D.Aquarium;

/// <summary>What a garden eel is doing.</summary>
public enum GardenEelState
{
    /// <summary>Standing tall out of its burrow, facing the current, picking plankton.</summary>
    Out,
    /// <summary>Shooting back down into the sand.</summary>
    Diving,
    /// <summary>Gone: only the burrow shows.</summary>
    Hidden,
    /// <summary>Coming back out a little at a time, stopping to check.</summary>
    Peeking
}

/// <summary>One eel of a <see cref="GardenEelSim"/> colony. Positions are tank pixels.</summary>
public sealed class GardenEel
{
    internal GardenEel(int index, GardenEelKind kind, string? name, float x, float baseY, int row, float length)
    {
        Index = index;
        Look = kind.Look;
        LabelEn = kind.LabelEn;
        Name = name;
        X = x;
        BaseY = baseY;
        Row = row;
        Length = length;
    }

    public int Index { get; }
    /// <summary>Colour pattern: "spotted" or "splendid".</summary>
    public string Look { get; }
    public string LabelEn { get; }
    public string? Name { get; }
    /// <summary>Burrow mouth.</summary>
    public float X { get; }
    public float BaseY { get; }
    /// <summary>Depth row: 0 at the back (smaller, drawn first) to 2 at the front.</summary>
    public int Row { get; }
    /// <summary>Length when fully out of the sand.</summary>
    public float Length { get; }

    /// <summary>0 hidden .. 1 fully out.</summary>
    public float Out { get; internal set; } = 1f;
    public GardenEelState State { get; internal set; } = GardenEelState.Out;
    /// <summary>-1 facing left, +1 facing right (always into the current).</summary>
    public int Facing { get; internal set; } = -1;
    /// <summary>0..1 lunge of the head toward a bit of plankton.</summary>
    public float Snap { get; internal set; }
    public float SnapDx { get; internal set; }
    public float SnapDy { get; internal set; }
    public float SwayPhase { get; internal set; }

    public string LabelWithName => string.IsNullOrEmpty(Name) ? LabelEn : $"{Name} · {LabelEn}";

    internal float Timer;
    internal float Target;
    internal float DiveDelay = -1f;
    internal float Fear;
    internal float SnapCooldown;
}

/// <summary>A drifting speck of plankton the eels snap at.</summary>
public sealed class Speck
{
    public float X;
    public float Y;
    public float Wobble;
}

/// <summary>
/// A colony of garden eels in a sand bed. They rise out of their burrows, lean into a slow
/// current that now and then reverses, sway, and snap at plankton drifting past. A tap on the
/// glass sends the nearest ones diving into the sand, and the fright ripples out to their
/// neighbours; then they come back up a little at a time. Pure and seeded.
/// </summary>
public sealed class GardenEelSim
{
    public const float DiveSpeed = 4.5f;
    private const float RiseSpeed = 0.32f;
    private const float NeighbourReach = 30f;
    private readonly List<GardenEel> _eels = new();
    private readonly List<Speck> _plankton = new();
    private readonly Random _rng;
    private float _time;

    public GardenEelSim(float width, float height, float sandY, GardenEelDef def, int seed)
    {
        Width = width;
        Height = height;
        SandY = sandY;
        _rng = new Random(seed);

        var kinds = new List<GardenEelKind>();
        foreach (var k in def.Kinds)
        {
            for (var i = 0; i < k.Count; i++)
                kinds.Add(k);
        }

        // mix the looks, then deal the eels out over three rows of burrows
        for (var i = kinds.Count - 1; i > 0; i--)
        {
            var j = _rng.Next(i + 1);
            (kinds[i], kinds[j]) = (kinds[j], kinds[i]);
        }

        const int rows = 3;
        for (var i = 0; i < kinds.Count; i++)
        {
            var row = i % rows;
            var perRow = (kinds.Count + rows - 1 - row) / rows;
            var slot = i / rows;
            var margin = 18f;
            var span = width - margin * 2f;
            var x = margin + span * (slot + 0.5f) / Math.Max(1, perRow) + RandRange(-6f, 6f) + (row - 1) * 7f;
            var baseY = sandY + 5f + row * 9f;
            var scale = 0.72f + row * 0.14f;
            var length = (row == 0 ? RandRange(30f, 42f) : RandRange(36f, 56f)) * scale / 0.86f;
            string? name = i < def.Names.Count ? def.Names[i] : null;
            var eel = new GardenEel(i, kinds[i], name, Math.Clamp(x, 8f, width - 8f), baseY, row, length)
            {
                SwayPhase = RandRange(0f, MathF.PI * 2f),
                SnapCooldown = RandRange(0f, 3f)
            };
            _eels.Add(eel);
        }

        _eels.Sort((a, b) => a.Row != b.Row ? a.Row.CompareTo(b.Row) : a.X.CompareTo(b.X));
        for (var i = 0; i < 18; i++)
            _plankton.Add(new Speck { X = RandRange(0f, width), Y = RandRange(8f, sandY - 4f), Wobble = RandRange(0f, 6f) });
        Current = 7f;
    }

    public float Width { get; }
    public float Height { get; }
    /// <summary>Top of the sand bed.</summary>
    public float SandY { get; }
    /// <summary>Current along the tank in px/s: positive flows to the right.</summary>
    public float Current { get; private set; }
    public float Time => _time;
    /// <summary>Back row first, so they can be drawn in order.</summary>
    public IReadOnlyList<GardenEel> Eels => _eels;
    public IReadOnlyList<Speck> Plankton => _plankton;

    public void Update(float dt)
    {
        if (dt <= 0f)
            return;
        dt = MathF.Min(dt, 0.1f);
        _time += dt;
        // a slow tide that swings round every couple of minutes
        Current = 9f * MathF.Sin(_time * 0.045f + 0.9f) + 2.5f * MathF.Sin(_time * 0.31f);
        StepPlankton(dt);
        foreach (var e in _eels)
            StepEel(e, dt);
    }

    /// <summary>A tap on the glass: eels near it dive, and the fright spreads to their neighbours.</summary>
    public void Startle(float x, float y, float radius = 70f)
    {
        foreach (var e in _eels)
        {
            var d = MathF.Abs(e.X - x) + MathF.Max(0f, MathF.Abs(e.BaseY - e.Length * e.Out * 0.5f - y) - 20f) * 0.5f;
            if (d > radius * 2f)
                continue;
            if (d > radius && _rng.NextDouble() < 0.5)
                continue;
            ScheduleDive(e, d / 260f, 1f);
        }
    }

    /// <summary>A point along the eel's body: <paramref name="s"/> 0 at the burrow, 1 at the head.</summary>
    public void PointAt(GardenEel e, float s, out float x, out float y)
    {
        var visible = e.Length * e.Out;
        var lean = Math.Clamp(Current / 10f, -1f, 1f);
        var sway = MathF.Sin(e.SwayPhase + s * 1.9f) * 1.6f * s;
        // the body bows downstream; the neck hooks back so the head faces upstream
        x = e.X + lean * visible * 0.22f * s * s + sway;
        y = e.BaseY - visible * s;
        if (s > 0.82f)
        {
            var k = (s - 0.82f) / 0.18f;
            x += e.Facing * k * k * 4f;
            y += k * k * 2.5f;
        }

        if (s > 0.6f && e.Snap > 0f)
        {
            var k = (s - 0.6f) / 0.4f * e.Snap;
            x += e.SnapDx * k;
            y += e.SnapDy * k;
        }
    }

    public GardenEel? HitTest(float x, float y, float pad = 3f)
    {
        // front rows first
        for (var i = _eels.Count - 1; i >= 0; i--)
        {
            var e = _eels[i];
            if (e.Out < 0.08f)
                continue;
            for (var k = 0; k <= 6; k++)
            {
                PointAt(e, k / 6f, out var px, out var py);
                if (MathF.Abs(px - x) <= 2f + pad && MathF.Abs(py - y) <= 4f + pad)
                    return e;
            }
        }

        return null;
    }

    private void ScheduleDive(GardenEel e, float delay, float fear)
    {
        if (e.State is GardenEelState.Diving or GardenEelState.Hidden)
            return;
        if (e.DiveDelay < 0f || delay < e.DiveDelay)
            e.DiveDelay = MathF.Max(0f, delay);
        e.Fear = MathF.Max(e.Fear, fear);
    }

    /// <summary>Starts a dive; neighbours catch some of the fright, less with every hand-on.</summary>
    private void StartDive(GardenEel e)
    {
        e.State = GardenEelState.Diving;
        e.DiveDelay = -1f;
        e.Snap = 0f;
        var passOn = e.Fear * 0.55f;
        e.Fear = 0f;
        if (passOn < 0.25f)
            return;
        foreach (var n in _eels)
        {
            if (n == e || MathF.Abs(n.X - e.X) > NeighbourReach || n.State is GardenEelState.Diving or GardenEelState.Hidden)
                continue;
            if (_rng.NextDouble() < 0.7)
                ScheduleDive(n, RandRange(0.08f, 0.22f), passOn);
        }
    }

    private void StepEel(GardenEel e, float dt)
    {
        e.SwayPhase += dt * (0.9f + e.Index % 5 * 0.12f);
        e.Snap = MathF.Max(0f, e.Snap - dt * 3.5f);
        e.SnapCooldown -= dt;

        // face into the current, with a little hysteresis so they don't flicker at slack water
        if (Current > 1.2f)
            e.Facing = -1;
        else if (Current < -1.2f)
            e.Facing = 1;

        if (e.DiveDelay >= 0f)
        {
            e.DiveDelay -= dt;
            if (e.DiveDelay < 0f)
                StartDive(e);
        }

        switch (e.State)
        {
            case GardenEelState.Diving:
                e.Out = MathF.Max(0f, e.Out - DiveSpeed * dt);
                if (e.Out <= 0f)
                {
                    e.State = GardenEelState.Hidden;
                    e.Timer = RandRange(2.5f, 6.5f);
                }

                break;
            case GardenEelState.Hidden:
                e.Timer -= dt;
                if (e.Timer <= 0f)
                {
                    e.State = GardenEelState.Peeking;
                    e.Target = RandRange(0.18f, 0.32f);
                    e.Timer = 0f;
                }

                break;
            case GardenEelState.Peeking:
                if (e.Timer > 0f)
                {
                    e.Timer -= dt;                         // holding still, checking the coast is clear
                    break;
                }

                e.Out = MathF.Min(e.Target, e.Out + RiseSpeed * dt);
                if (e.Out >= e.Target)
                {
                    if (e.Target >= 1f)
                    {
                        e.State = GardenEelState.Out;
                        break;
                    }

                    e.Timer = RandRange(0.5f, 1.8f);
                    e.Target = MathF.Min(1f, e.Target + RandRange(0.22f, 0.4f));
                }

                break;
            default:
                e.Out = MathF.Min(1f, e.Out + RiseSpeed * dt);
                if (e.SnapCooldown <= 0f && e.Out > 0.85f)
                    TrySnap(e);
                break;
        }
    }

    private void TrySnap(GardenEel e)
    {
        PointAt(e, 1f, out var hx, out var hy);
        foreach (var p in _plankton)
        {
            var dx = p.X - hx;
            var dy = p.Y - hy;
            if (dx * dx + dy * dy > 10f * 10f)
                continue;
            e.Snap = 1f;
            e.SnapDx = Math.Clamp(dx, -5f, 5f);
            e.SnapDy = Math.Clamp(dy, -4f, 4f);
            e.SnapCooldown = RandRange(1.2f, 3f);
            Respawn(p);
            return;
        }
    }

    private void StepPlankton(float dt)
    {
        foreach (var p in _plankton)
        {
            p.Wobble += dt;
            p.X += (Current * 1.1f + MathF.Sin(p.Wobble * 1.3f) * 2f) * dt;
            p.Y += MathF.Sin(p.Wobble * 0.9f) * 3f * dt;
            p.Y = Math.Clamp(p.Y, 6f, SandY - 2f);
            if (p.X < -4f || p.X > Width + 4f)
                Respawn(p);
        }
    }

    /// <summary>Plankton always comes in on the upstream side.</summary>
    private void Respawn(Speck p)
    {
        p.X = Current >= 0f ? RandRange(-3f, 0f) : Width + RandRange(0f, 3f);
        p.Y = RandRange(SandY - 70f, SandY - 6f);
        p.Wobble = RandRange(0f, 6f);
    }

    private float RandRange(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
}
