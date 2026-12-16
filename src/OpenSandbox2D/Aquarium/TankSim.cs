namespace OpenSandbox2D.Aquarium;

/// <summary>
/// A tank full of swimmers, stepped with delta time. Pure and seeded: the same residents and
/// seed always swim the same way. Coordinates are tank pixels, (0,0) top-left.
/// Patrol species cruise end to end and may leave the window before turning back; hover fish
/// dart and pause; schools hold slots around a wandering centre (swirling, for a bait ball).
/// </summary>
public sealed class TankSim
{
    private const float TurnSeconds = 0.32f;
    private readonly List<Swimmer> _swimmers = new();
    private readonly List<School> _schools = new();
    private readonly Random _rng;
    private float _time;

    public TankSim(float width, float height, IEnumerable<TankResident> residents, int seed)
    {
        Width = width;
        Height = height;
        _rng = new Random(seed);
        var order = 0;
        foreach (var r in residents)
        {
            School? school = null;
            if (r.Species.Style == SwimStyle.School && r.Count > 0)
            {
                school = NewSchool(r.Species);
                _schools.Add(school);
            }

            for (var i = 0; i < r.Count; i++)
            {
                var name = i < r.Names.Count ? r.Names[i] : null;
                var s = new Swimmer(r.Species, r.Size, name, order++)
                {
                    SpeedScale = 0.85f + (float)_rng.NextDouble() * 0.3f,
                    Phase = (float)(_rng.NextDouble() * Math.PI * 2),
                    Wobble = (float)(_rng.NextDouble() * Math.PI * 2),
                    School = school
                };
                Place(s);
                _swimmers.Add(s);
                school?.Members.Add(s);
            }
        }

        // calves find their mothers
        foreach (var s in _swimmers)
        {
            if (s.Species.Follow is not { } follow)
                continue;
            s.Leader = _swimmers.FirstOrDefault(o => o != s &&
                string.Equals(o.Species.Id, follow, StringComparison.OrdinalIgnoreCase));
            if (s.Leader is { } mom)
            {
                s.X = mom.X - mom.Facing * mom.Width * 0.4f;
                s.Y = Math.Clamp(mom.Y + mom.Height * 0.45f, 0f, height);
                s.Facing = mom.Facing;
                s.Vx = mom.Vx;
            }
        }
    }

    public float Width { get; }
    public float Height { get; }
    public float Time => _time;
    public IReadOnlyList<Swimmer> Swimmers => _swimmers;

    public void Update(float dt)
    {
        if (dt <= 0f)
            return;
        dt = Math.Min(dt, 0.1f);
        _time += dt;
        foreach (var school in _schools)
            StepSchool(school, dt);
        foreach (var s in _swimmers)
            StepSwimmer(s, dt);
    }

    /// <summary>A tap on the glass at (x, y): skittish fish nearby bolt away, their school with them;
    /// drifting jellies are nudged by the pressure wave, and the ones that glow light up.</summary>
    public void Startle(float x, float y, float radius = 80f)
    {
        foreach (var s in _swimmers)
        {
            if (s.Species.Style == SwimStyle.Drift)
            {
                Nudge(s, x, y, radius);
                continue;
            }

            if (!s.Species.Skittish)
                continue;
            var dx = s.X - x;
            var dy = s.Y - y;
            var d = MathF.Sqrt(dx * dx + dy * dy);
            if (d > radius)
                continue;
            if (d < 0.5f)
            {
                dx = _rng.NextDouble() < 0.5 ? -1f : 1f;
                dy = 0f;
                d = 1f;
            }

            var kick = s.Species.Speed * 3.2f * (1f - d / radius * 0.5f);
            s.Vx += dx / d * kick;
            s.Vy += dy / d * kick * 0.6f;
            s.Fright = 1.2f;
            s.Pause = 0f;
            s.TargetX = Math.Clamp(s.X + dx / d * 120f, s.Width / 2f, Width - s.Width / 2f);
            s.TargetY = BandY(s.Species.BandTop, s.Species.BandBottom, s.Y + dy / d * 50f);
            if (s.School is { } school)
            {
                school.TargetX = Math.Clamp(school.X + dx / d * 140f, Width * 0.1f, Width * 0.9f);
                school.TargetY = BandY(school.BandTop, school.BandBottom, school.Y + dy / d * 60f);
            }
        }
    }

    private static void Nudge(Swimmer s, float x, float y, float radius)
    {
        var dx = s.X - x;
        var dy = s.Y - y;
        var d = MathF.Sqrt(dx * dx + dy * dy);
        // the knock carries through the water: glowing jellies flash across most of the tank
        var glowReach = radius * 4f;
        if (s.Species.Glows && d < glowReach)
            s.Glow = MathF.Max(s.Glow, 1.2f + 1.4f * (1f - d / glowReach));
        var reach = radius * 1.3f;
        if (d > reach)
            return;
        if (d < 0.5f)
        {
            dx = 0f;
            dy = -1f;
            d = 1f;
        }

        var push = 30f * (1f - d / reach);
        s.Vx += dx / d * push;
        s.Vy += dy / d * push;
    }

    // ------------------------------------------------------------------ setup
    private School NewSchool(SpeciesDef sp)
    {
        var school = new School
        {
            X = Width * (0.25f + (float)_rng.NextDouble() * 0.5f),
            Y = BandY(sp.BandTop, sp.BandBottom, Height * (sp.BandTop + sp.BandBottom) / 2f),
            Speed = sp.Speed * 0.7f,
            Turn = MathF.Min(sp.Turn, 1.2f),
            BandTop = sp.BandTop,
            BandBottom = sp.BandBottom,
            Spread = sp.Spread,
            Swirl = sp.Swirl
        };
        PickSchoolTarget(school);
        return school;
    }

    private void Place(Swimmer s)
    {
        var sp = s.Species;
        if (sp.Style == SwimStyle.Drift)
        {
            // anywhere in the tank, pointing roughly up
            var a = (float)(_rng.NextDouble() * Math.PI * 2);
            var r = MathF.Sqrt((float)_rng.NextDouble()) * 0.9f;
            s.X = Width / 2f + MathF.Cos(a) * r * (Width / 2f - s.Width);
            s.Y = Height / 2f + MathF.Sin(a) * r * (Height / 2f - s.Height);
            s.Heading = RandRange(-0.5f, 0.5f);
            s.HeadingTarget = s.Heading;
            s.Pause = RandRange(0f, 4f);
            s.Facing = 1;
            return;
        }

        if (s.School is { } school)
        {
            s.SlotAngle = (float)(_rng.NextDouble() * Math.PI * 2);
            s.SlotRadius = school.Spread * MathF.Sqrt((float)_rng.NextDouble());
            s.SlotStretch = 1.4f + (float)_rng.NextDouble() * 0.6f;
            s.X = school.X + MathF.Cos(s.SlotAngle) * s.SlotRadius * s.SlotStretch;
            s.Y = school.Y + MathF.Sin(s.SlotAngle) * s.SlotRadius * 0.6f;
        }
        else if (sp.HasHome)
        {
            s.X = sp.HomeX * Width + RandRange(-sp.HomeRadius, sp.HomeRadius);
            s.Y = sp.HomeY * Height + RandRange(-sp.HomeRadius, sp.HomeRadius) * 0.6f;
        }
        else
        {
            var margin = s.Width / 2f;
            s.X = RandRange(margin, MathF.Max(margin + 1f, Width - margin));
            s.Y = BandY(sp.BandTop, sp.BandBottom, Height * RandRange(sp.BandTop, sp.BandBottom));
        }

        s.Facing = _rng.NextDouble() < 0.5 ? -1 : 1;
        s.Vx = s.Facing * sp.Speed * 0.6f;
        PickTarget(s);
    }

    // ------------------------------------------------------------------ schools
    private void StepSchool(School school, float dt)
    {
        var dx = school.TargetX - school.X;
        var dy = school.TargetY - school.Y;
        var d = MathF.Sqrt(dx * dx + dy * dy);
        if (d < 18f)
        {
            PickSchoolTarget(school);
            return;
        }

        var k = 1f - MathF.Exp(-school.Turn * dt);
        school.Vx += (dx / d * school.Speed - school.Vx) * k;
        school.Vy += (dy / d * school.Speed * 0.5f - school.Vy) * k;
        school.X += school.Vx * dt;
        school.Y += school.Vy * dt;
        school.Spin += school.Swirl * dt;
    }

    private void PickSchoolTarget(School school)
    {
        var margin = school.Spread * 1.6f + 10f;
        school.TargetX = RandRange(margin, MathF.Max(margin + 1f, Width - margin));
        school.TargetY = BandY(school.BandTop, school.BandBottom, Height * RandRange(school.BandTop, school.BandBottom));
    }

    // ------------------------------------------------------------------ swimmers
    private void StepSwimmer(Swimmer s, float dt)
    {
        var sp = s.Species;
        if (sp.Style == SwimStyle.Drift)
        {
            StepDrift(s, dt);
            return;
        }

        s.Fright = MathF.Max(0f, s.Fright - dt);
        var fright = s.Fright > 0f;
        var cruise = sp.Speed * s.SpeedScale;
        float tx, ty, speed, turn;

        if (s.School is { } school && !fright)
        {
            var a = s.SlotAngle + school.Spin;
            tx = school.X + MathF.Cos(a) * s.SlotRadius * s.SlotStretch;
            ty = school.Y + MathF.Sin(a) * s.SlotRadius * 0.6f;
            var (sepX, sepY) = Separation(s, school);
            tx += sepX;
            ty += sepY;
            var gap = MathF.Sqrt((tx - s.X) * (tx - s.X) + (ty - s.Y) * (ty - s.Y));
            speed = MathF.Min(cruise * 1.8f, school.Speed + gap * 1.5f);
            turn = sp.Turn;
        }
        else if (s.Leader is { } mom && !fright)
        {
            tx = mom.X - mom.Facing * mom.Width * 0.35f;
            ty = mom.Y + mom.Height * 0.5f + MathF.Sin(_time * 0.4f + s.Wobble) * 6f;
            var gap = MathF.Abs(tx - s.X);
            speed = MathF.Min(cruise * 1.6f, mom.Speed + gap * 0.5f);
            turn = sp.Turn;
        }
        else
        {
            if (s.Pause > 0f && !fright)
            {
                s.Pause -= dt;
                Drift(s, dt);
                Contain(s);
                Settle(s, dt);
                return;
            }

            var ddx = s.TargetX - s.X;
            var ddy = s.TargetY - s.Y;
            if (ddx * ddx + ddy * ddy < Arrive(s) * Arrive(s))
            {
                if (sp.Style == SwimStyle.Hover && !fright)
                    s.Pause = RandRange(0.4f, 2.6f);
                PickTarget(s);
            }

            tx = s.TargetX;
            ty = s.TargetY;
            speed = fright ? cruise * 2.6f : cruise;
            turn = fright ? sp.Turn * 2f : sp.Turn;
            if (sp.Style == SwimStyle.Hover && !fright)
            {
                var dist = MathF.Sqrt(ddx * ddx + ddy * ddy);
                speed *= Math.Clamp(dist / 30f, 0.35f, 1f);         // ease in to a stop
            }
        }

        var dx = tx - s.X;
        var dy = ty - s.Y;
        var d = MathF.Sqrt(dx * dx + dy * dy);
        var wantX = d > 0.01f ? dx / d * speed : 0f;
        var wantY = d > 0.01f ? dy / d * speed : 0f;
        // big animals climb and dive gently; their speed is mostly along the body
        var maxClimb = sp.Style == SwimStyle.Patrol ? speed * 0.35f : speed * 0.8f;
        wantY = Math.Clamp(wantY, -maxClimb, maxClimb);
        var k = 1f - MathF.Exp(-turn * dt);
        s.Vx += (wantX - s.Vx) * k;
        s.Vy += (wantY - s.Vy) * k;
        if (!fright && sp.Style == SwimStyle.Patrol)
            s.Vy += MathF.Sin(_time * 0.5f + s.Wobble) * 1.5f * dt;   // a slow rise and fall
        s.X += s.Vx * dt;
        s.Y += s.Vy * dt;
        Contain(s);
        Settle(s, dt);
    }

    /// <summary>
    /// A jelly: each beat of the bell pushes it the way it points; between beats it sinks a
    /// little. The tank's current (the species' swirl, px/s) carries everything round in a slow
    /// circle, and a soft wall keeps them off the glass. Comb jellies (no beat) glide steadily.
    /// </summary>
    private void StepDrift(Swimmer s, float dt)
    {
        var sp = s.Species;
        s.Glow = MathF.Max(0f, s.Glow - dt);

        // wander: every few seconds pick a new lean; near the floor always point up
        s.Pause -= dt;
        var fromBottom = (Height - s.Y) / Height;
        if (s.Pause <= 0f)
        {
            s.Pause = RandRange(3f, 8f);
            s.HeadingTarget = fromBottom < 0.25f ? RandRange(-0.3f, 0.3f) : RandRange(-1.1f, 1.1f);
        }

        if (fromBottom < 0.18f)
            s.HeadingTarget = Math.Clamp(s.HeadingTarget, -0.3f, 0.3f);
        s.Heading += (s.HeadingTarget - s.Heading) * (1f - MathF.Exp(-sp.Turn * dt));

        float thrust;
        if (sp.Beat > 0f)
        {
            s.Phase += dt * sp.Beat * MathF.PI * 2f * s.SpeedScale;
            if (s.Phase > MathF.PI * 2f)
                s.Phase -= MathF.PI * 2f;
            var beat = MathF.Max(0f, MathF.Sin(s.Phase));
            thrust = beat * beat * sp.Speed * 4f;
            s.Vy += 4f * dt;                                       // sink between beats
        }
        else
        {
            s.Phase += dt * 6f;                                    // cilia shimmer clock
            thrust = sp.Speed * 0.9f;
        }

        s.Vx += MathF.Sin(s.Heading) * thrust * dt;
        s.Vy -= MathF.Cos(s.Heading) * thrust * dt;
        var drag = MathF.Exp(-1.4f * dt);
        s.Vx *= drag;
        s.Vy *= drag;

        // the circling current and the soft wall, on an ellipse inside the glass
        var cx = Width / 2f;
        var cy = Height / 2f;
        var rx = MathF.Max(8f, Width / 2f - s.Width * 0.6f - 6f);
        var ry = MathF.Max(8f, Height / 2f - s.Height - 6f);
        var nx = (s.X - cx) / rx;
        var ny = (s.Y - cy) / ry;
        var r = MathF.Sqrt(nx * nx + ny * ny);
        var flowX = 0f;
        var flowY = 0f;
        if (r > 0.001f && sp.Swirl != 0f)
        {
            var k = MathF.Min(1f, r * 1.4f) * sp.Swirl;
            flowX = -ny / r * k * (rx / MathF.Max(rx, ry));
            flowY = nx / r * k * (ry / MathF.Max(rx, ry));
        }

        if (r > 0.88f)
        {
            var inward = (r - 0.88f) * 60f;
            s.Vx -= nx / r * inward * dt;
            s.Vy -= ny / r * inward * dt;
        }

        s.X += (s.Vx + flowX) * dt;
        s.Y += (s.Vy + flowY) * dt;
        var hw = s.Width / 2f;
        var hh = s.Height / 2f;
        s.X = Math.Clamp(s.X, hw, Width - hw);
        s.Y = Math.Clamp(s.Y, hh, Height - hh);
    }

    /// <summary>School mates keep a body's length apart instead of piling onto one slot.</summary>
    private static (float X, float Y) Separation(Swimmer s, School school)
    {
        float sx = 0f, sy = 0f;
        foreach (var o in school.Members)
        {
            if (o == s)
                continue;
            var dx = s.X - o.X;
            var dy = (s.Y - o.Y) * 1.8f;                 // stacked vertically is fine, side by side less so
            var min = (s.Width + o.Width) * 0.42f;
            var d2 = dx * dx + dy * dy;
            if (d2 >= min * min)
                continue;
            if (d2 < 0.0001f)
            {
                dx = s.Order < o.Order ? -1f : 1f;
                dy = 0f;
                d2 = 1f;
            }

            var d = MathF.Sqrt(d2);
            var push = (min - d) / min * min;
            sx += dx / d * push;
            sy += dy / d * push * 0.5f;
        }

        return (sx, sy);
    }

    /// <summary>Paused hover fish hang in place, finning slowly.</summary>
    private static void Drift(Swimmer s, float dt)
    {
        var k = 1f - MathF.Exp(-3f * dt);
        s.Vx -= s.Vx * k;
        s.Vy -= s.Vy * k;
        s.X += s.Vx * dt;
        s.Y += s.Vy * dt;
    }

    /// <summary>Facing, turn progress and tail phase follow the velocity.</summary>
    private static void Settle(Swimmer s, float dt)
    {
        var face = s.Facing;
        if (s.Vx > 2.5f)
            face = 1;
        else if (s.Vx < -2.5f)
            face = -1;
        if (face != s.Facing)
        {
            s.Facing = face;
            s.Turn = 0f;
        }

        var turnTime = TurnSeconds + s.Width / 260f;
        s.Turn = MathF.Min(1f, s.Turn + dt / turnTime);
        var effort = 0.45f + 0.55f * MathF.Min(2f, s.Speed / MathF.Max(1f, s.Species.Speed));
        s.Phase += dt * s.Species.Beat * MathF.PI * 2f * effort;
        if (s.Phase > MathF.PI * 2f)
            s.Phase -= MathF.PI * 2f;
    }

    private float Arrive(Swimmer s) => s.Species.Style == SwimStyle.Patrol ? 24f : 6f;

    private void PickTarget(Swimmer s)
    {
        var sp = s.Species;
        if (sp.Style == SwimStyle.Patrol)
        {
            // head for the far end, often past the glass, sometimes a mid-tank turn
            var goRight = s.X < Width / 2f;
            var beyond = _rng.NextDouble() < 0.6 ? s.Width * 0.55f : -Width * 0.12f;
            s.TargetX = goRight ? Width + beyond : -beyond;
            s.TargetY = BandY(sp.BandTop, sp.BandBottom, Height * RandRange(sp.BandTop, sp.BandBottom));
            return;
        }

        if (sp.HasHome)
        {
            s.TargetX = sp.HomeX * Width + RandRange(-sp.HomeRadius, sp.HomeRadius);
            s.TargetY = sp.HomeY * Height + RandRange(-sp.HomeRadius, sp.HomeRadius) * 0.6f;
            return;
        }

        var margin = s.Width / 2f + 2f;
        s.TargetX = Math.Clamp(s.X + RandRange(-90f, 90f), margin, Width - margin);
        s.TargetY = BandY(sp.BandTop, sp.BandBottom, s.Y + RandRange(-40f, 40f));
    }

    /// <summary>Keeps everything inside the tank; patrol animals may leave the window sideways.</summary>
    private void Contain(Swimmer s)
    {
        var hw = s.Width / 2f;
        var hh = s.Height / 2f;
        if (s.Species.Style == SwimStyle.Patrol)
        {
            s.X = Math.Clamp(s.X, -s.Width, Width + s.Width);
        }
        else
        {
            if (s.X < hw)
            {
                s.X = hw;
                s.Vx = MathF.Abs(s.Vx) * 0.3f;
            }
            else if (s.X > Width - hw)
            {
                s.X = Width - hw;
                s.Vx = -MathF.Abs(s.Vx) * 0.3f;
            }
        }

        if (s.Y < hh)
        {
            s.Y = hh;
            s.Vy = MathF.Abs(s.Vy) * 0.3f;
        }
        else if (s.Y > Height - hh)
        {
            s.Y = Height - hh;
            s.Vy = -MathF.Abs(s.Vy) * 0.3f;
        }
    }

    private float BandY(float top, float bottom, float y) =>
        Math.Clamp(y, Height * top, MathF.Max(Height * top, Height * bottom));

    private float RandRange(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
}

/// <summary>How many of a species to put in a tank, their names, and their sprite size.</summary>
public sealed record TankResident(SpeciesDef Species, int Count, IReadOnlyList<string> Names, SwimmerSize Size);
