namespace OpenSandbox2D.Arena;

/// <summary>
/// What one bot remembers about one enemy: where it was last seen or heard, how it was moving, and what the
/// bot could read off it at that moment (weapon, health, injuries). Pure C#.
/// </summary>
public sealed class ArenaEnemyTrack
{
    public string Key = "";
    /// <summary>A position estimate exists (seen or heard within <see cref="ArenaEnemyTracker.ForgetAfterSeconds"/>).</summary>
    public bool Known;
    /// <summary>In sight this tick.</summary>
    public bool Visible;
    /// <summary>The position came from a gunshot or a hit, not from sight.</summary>
    public bool Heard;
    public float X, Y;
    /// <summary>Velocity estimated from consecutive sightings, px/s (zero when not in sight).</summary>
    public float VelX, VelY;
    /// <summary>Seconds since the position was last updated.</summary>
    public float SinceSeen = 99f;
    public float Health = 1f;
    public float Armor;
    /// <summary><see cref="ArenaNeuralObs.WeaponClassIndex"/> of the weapon last seen in its hands, -1 unknown.</summary>
    public int WeaponClass = -1;
    public float SpeedScale = 1f;
    public bool OneArmed, Disarmed, Bleeding, Reloading, SpawnProtected, IsHunter;
    /// <summary>Cosine between its aim and the direction to the observer, while in sight.</summary>
    public float FacingMe;

    public void Forget()
    {
        Known = false;
        Visible = false;
        Heard = false;
        VelX = VelY = 0f;
        SinceSeen = 99f;
    }

    public void CopyFrom(ArenaEnemyTrack o)
    {
        Key = o.Key;
        Known = o.Known;
        Visible = o.Visible;
        Heard = o.Heard;
        X = o.X;
        Y = o.Y;
        VelX = o.VelX;
        VelY = o.VelY;
        SinceSeen = o.SinceSeen;
        Health = o.Health;
        Armor = o.Armor;
        WeaponClass = o.WeaponClass;
        SpeedScale = o.SpeedScale;
        OneArmed = o.OneArmed;
        Disarmed = o.Disarmed;
        Bleeding = o.Bleeding;
        Reloading = o.Reloading;
        SpawnProtected = o.SpawnProtected;
        IsHunter = o.IsHunter;
        FacingMe = o.FacingMe;
    }
}

/// <summary>
/// A bot's memory of every enemy in the match. Positions fade after <see cref="ForgetAfterSeconds"/> without
/// news and are dropped when the bot respawns; what it learned about each enemy (weapon, injuries) stays until
/// it sees that enemy again. Pure C#, no allocations after the first tick of a match.
/// </summary>
public sealed class ArenaEnemyTracker
{
    public const float ForgetAfterSeconds = 12f;
    private const float VelocitySmoothing = 0.5f;

    private readonly List<ArenaEnemyTrack> _tracks = new();

    public IReadOnlyList<ArenaEnemyTrack> Tracks => _tracks;

    public ArenaEnemyTrack Get(string key)
    {
        for (int i = 0; i < _tracks.Count; i++)
            if (string.Equals(_tracks[i].Key, key, StringComparison.OrdinalIgnoreCase))
                return _tracks[i];
        var t = new ArenaEnemyTrack { Key = key };
        _tracks.Add(t);
        return t;
    }

    /// <summary>The track for <paramref name="key"/>, or null if this enemy was never noticed.</summary>
    public ArenaEnemyTrack? Find(string key)
    {
        for (int i = 0; i < _tracks.Count; i++)
            if (string.Equals(_tracks[i].Key, key, StringComparison.OrdinalIgnoreCase))
                return _tracks[i];
        return null;
    }

    /// <summary>Ages every estimate by <paramref name="dt"/> and clears the per-tick sight flags.</summary>
    public void BeginTick(float dt)
    {
        foreach (var t in _tracks)
        {
            t.Visible = false;
            if (!t.Known)
                continue;
            t.SinceSeen += dt;
            if (t.SinceSeen > ForgetAfterSeconds)
                t.Forget();
        }
    }

    /// <summary>Records a sighting at (<paramref name="x"/>, <paramref name="y"/>). Call after <see cref="BeginTick"/>.</summary>
    public static void See(ArenaEnemyTrack t, float x, float y)
    {
        if (t.Known && !t.Heard && t.SinceSeen <= 0.3f && t.SinceSeen > 1e-4f)
        {
            float vx = (x - t.X) / t.SinceSeen;
            float vy = (y - t.Y) / t.SinceSeen;
            t.VelX = VelocitySmoothing * t.VelX + (1f - VelocitySmoothing) * vx;
            t.VelY = VelocitySmoothing * t.VelY + (1f - VelocitySmoothing) * vy;
        }
        else
        {
            t.VelX = t.VelY = 0f;
        }
        t.X = x;
        t.Y = y;
        t.Known = true;
        t.Visible = true;
        t.Heard = false;
        t.SinceSeen = 0f;
    }

    /// <summary>Records a sound or hit from (<paramref name="x"/>, <paramref name="y"/>) that is <paramref name="age"/> seconds old.</summary>
    public static void Hear(ArenaEnemyTrack t, float x, float y, float age)
    {
        if (t.Visible || (t.Known && t.SinceSeen <= age))
            return;
        t.X = x;
        t.Y = y;
        t.Known = true;
        t.Heard = true;
        t.VelX = t.VelY = 0f;
        t.SinceSeen = MathF.Max(0f, age);
    }

    /// <summary>On respawn: positions are stale, what was learned about each enemy is kept.</summary>
    public void ForgetPositions()
    {
        foreach (var t in _tracks)
            t.Forget();
    }

    public void Clear() => _tracks.Clear();

    public void CopyFrom(ArenaEnemyTracker o)
    {
        while (_tracks.Count < o._tracks.Count)
            _tracks.Add(new ArenaEnemyTrack());
        if (_tracks.Count > o._tracks.Count)
            _tracks.RemoveRange(o._tracks.Count, _tracks.Count - o._tracks.Count);
        for (int i = 0; i < o._tracks.Count; i++)
            _tracks[i].CopyFrom(o._tracks[i]);
    }
}
