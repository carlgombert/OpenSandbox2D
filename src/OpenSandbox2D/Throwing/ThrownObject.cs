namespace OpenSandbox2D.Throwing;

public enum ThrowPhase
{
    /// <summary>Lying loose on the ground; can be lifted.</summary>
    Resting,
    /// <summary>Held overhead by someone (<see cref="ThrownObject.HolderPlayerId"/> or <see cref="ThrownObject.HolderNpcId"/>).</summary>
    Held,
    /// <summary>In the air.</summary>
    Flying,
    /// <summary>On the ground, still skidding.</summary>
    Sliding,
    /// <summary>Broken, or turned back into what it was (a pickup, a running chicken, a body): remove it.</summary>
    Gone
}

/// <summary>
/// A loose, held or flying throwable. Position is the ground point under it (world px) and <see cref="Z"/> its height
/// above that ground. Pure state; <see cref="ThrowPhysics"/> moves it.
/// </summary>
public sealed class ThrownObject
{
    public ThrownObject(int id, ThrowableDef def, ThrowSource source, string key)
    {
        Id = id;
        Def = def;
        Source = source;
        Key = key;
    }

    public int Id { get; }
    public ThrowableDef Def { get; }
    public ThrowSource Source { get; }
    /// <summary>Prop id, item id, critter id or NPC id, by <see cref="Source"/>.</summary>
    public string Key { get; }
    /// <summary>Stack size of an item.</summary>
    public int Count { get; init; } = 1;
    /// <summary>A critter's look (white, brown, rooster), or a prop drawn mirrored ("flip").</summary>
    public string Variant { get; init; } = "";

    public ThrowPhase Phase { get; set; } = ThrowPhase.Resting;
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Vz { get; set; }
    /// <summary>Drawn rotation, radians; <see cref="Spin"/> turns it while airborne.</summary>
    public float Angle { get; set; }
    public float Spin { get; set; }
    /// <summary>Seconds since it last changed phase.</summary>
    public float Age { get; set; }

    /// <summary>Player who holds it, or who threw it (never struck by their own throw). -1 = none.</summary>
    public int HolderPlayerId { get; set; } = -1;
    public string? HolderNpcId { get; set; }
    public int ThrowerPlayerId { get; set; } = -1;
    public string? ThrowerNpcId { get; set; }

    /// <summary>LAN: the object's id on every machine (empty in a solo game).</summary>
    public string NetId { get; set; } = "";
    /// <summary>LAN: what the host's ledger calls the thing while it is held (see <c>ThrowLedger</c>).</summary>
    public string ClaimKey { get; set; } = "";
    /// <summary>
    /// LAN: a copy of another machine's throw. It flies here for the eye and can strike the local player, but its
    /// owner decides where it ends and the host applies what it does to NPCs.
    /// </summary>
    public bool NetMirror { get; set; }

    /// <summary>Ids of people this throw already struck (each is hit once).</summary>
    public HashSet<string> Struck { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool Airborne => Phase == ThrowPhase.Flying;
    public bool Moving => Phase is ThrowPhase.Flying or ThrowPhase.Sliding;
    public float GroundSpeed => MathF.Sqrt(Vx * Vx + Vy * Vy);

    /// <summary>Lifted: in someone's hands, nothing left of the last throw.</summary>
    public void Hold(int playerId, string? npcId)
    {
        Phase = ThrowPhase.Held;
        HolderPlayerId = playerId;
        HolderNpcId = npcId;
        Vx = Vy = Vz = 0f;
        Spin = 0f;
        Angle = 0f;
        Age = 0f;
        Struck.Clear();
    }

    /// <summary>Let go with a velocity: it flies, and remembers who threw it.</summary>
    public void Release(in ThrowLaunch launch, float spin)
    {
        ThrowerPlayerId = HolderPlayerId;
        ThrowerNpcId = HolderNpcId;
        HolderPlayerId = -1;
        HolderNpcId = null;
        Vx = launch.Vx;
        Vy = launch.Vy;
        Vz = launch.Vz;
        Spin = spin;
        Phase = ThrowPhase.Flying;
        Age = 0f;
        Struck.Clear();
    }

    /// <summary>Set down gently where it is: no flight, no damage.</summary>
    public void SetDown()
    {
        HolderPlayerId = -1;
        HolderNpcId = null;
        Vx = Vy = Vz = 0f;
        Z = 0f;
        Spin = 0f;
        Angle = 0f;
        Phase = ThrowPhase.Resting;
        Age = 0f;
    }

    public bool ThrownBy(string targetId) =>
        string.Equals(ThrowerNpcId, targetId, StringComparison.OrdinalIgnoreCase);
}
