namespace OpenSandbox2D.Combat;

/// <summary>
/// A bullet. <see cref="X"/>/<see cref="Y"/> are its ground position; it is drawn
/// <see cref="Height"/> px above that (3/4 view), with a shadow at the ground point.
/// </summary>
public sealed class Projectile
{
    public float X { get; set; }
    public float Y { get; set; }
    public float PrevX { get; set; }
    public float PrevY { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public int Damage { get; }
    /// <summary>Player simulation id (0 local, 100+ remote), or -1 for NPC shots.</summary>
    public int OwnerPlayerId { get; }
    public string? OwnerNpcId { get; init; }
    /// <summary>Arena team id (-1 = non-arena, 0 = FFA, 1 = Alpha, 2 = Bravo).</summary>
    public int TeamId { get; init; } = -1;
    public string WeaponId { get; init; } = "";
    public ProjectileKind Kind { get; init; } = ProjectileKind.Bullet;
    public float BlastRadius { get; init; }
    public int BlastDamage { get; init; }
    public float SelfDamageScale { get; init; } = 0.65f;
    public bool IsExplosive => BlastRadius > 0f && BlastDamage > 0;
    public float Height { get; init; }
    public float Range { get; init; } = float.MaxValue;
    public float Drag { get; init; }
    public float Knockback { get; init; }
    public bool Pellet { get; init; }
    /// <summary>Fired by a mission ally (Zhenya in the bank): hits mission enemies only, never players or allies.</summary>
    public bool FromAlly { get; init; }
    /// <summary>A cutscene's scripted shot: flies, flashes and marks walls like any other, but never hurts anyone.</summary>
    public bool Harmless { get; init; }
    /// <summary>A scripted shot's victim: pellets end in this NPC's body (alive or just killed) as real ones would.</summary>
    public string? StopAtNpcId { get; init; }
    /// <summary>Optional drawn-world crosshair point when fired, used to resolve head/limb aim on steep vertical shots.</summary>
    public bool HasAimPoint { get; init; }
    public float AimX { get; init; }
    public float AimY { get; init; }
    /// <summary>Shared id across all pellets of one shot so follow-up pellets can tear a freshly downed target.</summary>
    public int ShotId { get; init; }
    public float Traveled { get; private set; }
    public float Age { get; private set; }
    public bool Alive { get; set; } = true;

    /// <summary>Fired by any player (local or remote): it can hit NPCs.</summary>
    public bool FromPlayer => OwnerPlayerId >= 0;
    /// <summary>Fired by another machine's player and replayed here.</summary>
    public bool IsRemote => Net.NetProtocol.IsRemoteSimId(OwnerPlayerId);
    /// <summary>Fired by the player at this keyboard.</summary>
    public bool FromLocalPlayer => FromPlayer && !IsRemote;
    public float Speed => MathF.Sqrt(Vx * Vx + Vy * Vy);

    public Projectile(float x, float y, float vx, float vy, int damage, int ownerPlayerId)
    {
        X = PrevX = x;
        Y = PrevY = y;
        Vx = vx;
        Vy = vy;
        Damage = damage;
        OwnerPlayerId = ownerPlayerId;
    }

    public void Step(float dt)
    {
        PrevX = X;
        PrevY = Y;
        if (Drag > 0f)
        {
            var k = MathF.Exp(-Drag * dt);
            Vx *= k;
            Vy *= k;
        }

        var mx = Vx * dt;
        var my = Vy * dt;
        X += mx;
        Y += my;
        Traveled += MathF.Sqrt(mx * mx + my * my);
        Age += dt;
    }
}
