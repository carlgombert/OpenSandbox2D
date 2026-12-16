namespace OpenSandbox2D.Police;

/// <summary>Tracks one dynamically dispatched militia officer managed by <see cref="PoliceSystem"/>.</summary>
public sealed class PoliceUnit
{
    public string NpcId { get; }
    public string ArchetypeId { get; }
    public int TargetPlayerId { get; set; }
    public PoliceRole Role { get; set; }
    public bool SirenLights { get; }
    public bool StandingDown { get; set; }
    public float StandDownTimer { get; set; }
    public float BarkCooldown { get; set; }
    public float WhistleCooldown { get; set; }
    public float LightPhase { get; set; }

    // Pending door breach when chasing a player into an interior
    public bool HasPendingBreach { get; set; }
    public string BreachTargetMapId { get; set; } = "";
    public int BreachSpawnX { get; set; }
    public int BreachSpawnY { get; set; }
    public float BreachDelay { get; set; }

    public PoliceUnit(
        string npcId,
        string archetypeId,
        int targetPlayerId,
        PoliceRole role,
        bool sirenLights,
        float lightPhase = 0f)
    {
        NpcId = npcId;
        ArchetypeId = archetypeId;
        TargetPlayerId = targetPlayerId;
        Role = role;
        SirenLights = sirenLights;
        LightPhase = lightPhase;
    }
}
