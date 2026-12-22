namespace OpenSandbox2D.Combat.Melee;

/// <summary>
/// A body in the melee simulation (the player or an NPC), refreshed by the world each frame. The foot point is the
/// body's ground position. Pure.
/// </summary>
public sealed class MeleeActor
{
    public MeleeActor(string id, Consciousness mind, Health health, int playerId = -1)
    {
        Id = id;
        Mind = mind;
        Health = health;
        PlayerId = playerId;
    }

    public string Id { get; }
    public Consciousness Mind { get; }
    public Health Health { get; }
    /// <summary>Simulation id of the player (-1 for NPCs).</summary>
    public int PlayerId { get; }
    public bool IsPlayer => PlayerId >= 0;
    /// <summary>True for a LAN remote player or a guest's mirror of a host-owned NPC.</summary>
    public bool IsRemote { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    /// <summary>Unit facing on the ground.</summary>
    public float FaceX { get; set; }
    public float FaceY { get; set; } = 1f;
    public MeleeFighter Fighter { get; } = new();
    internal bool Seen { get; set; }
    internal MeleeInput Input { get; set; }
}

/// <summary>One body's melee input for one frame. Attack and Grab are presses; Guard is held.</summary>
/// <param name="AimX">Unit attack direction (0,0 = the body's facing).</param>
/// <param name="TargetId">Preferred target (AI); the nearest body in front otherwise.</param>
public readonly record struct MeleeInput(
    bool Attack = false,
    bool Grab = false,
    bool Guard = false,
    float MoveX = 0f,
    float MoveY = 0f,
    float AimX = 0f,
    float AimY = 0f,
    bool Sprint = false,
    string? TargetId = null)
{
    public bool AnyPress => Attack || Grab;
}

/// <summary>The world as melee sees it: collision, walls and who may hurt whom.</summary>
public interface IMeleeWorld
{
    /// <summary>Moves a body by a collision-checked offset and updates its X/Y. Returns the distance actually moved.</summary>
    float Move(MeleeActor actor, float dx, float dy);
    /// <summary>A wall stands between two ground points (no punching through walls).</summary>
    bool Blocked(float x0, float y0, float x1, float y1);
    /// <summary>Whether <paramref name="attacker"/> may hit <paramref name="target"/> (mission allies, arena teams).</summary>
    bool CanHit(MeleeActor attacker, MeleeActor target);
}
