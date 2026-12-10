using FreeTown.Entities;

namespace FreeTown.Combat;

public enum CombatEventKind
{
    /// <summary>A gun went off. X/Y = muzzle ground point, Dir = aim.</summary>
    Shot,
    /// <summary>Bullet struck a wall or solid prop. Normal = wall face.</summary>
    WallImpact,
    /// <summary>Bullet ran out of range and dropped.</summary>
    Fizzle,
    NpcHit,
    NpcKilled,
    PlayerHit,
    PlayerKilled,
    /// <summary>A bullet struck another player's avatar (LAN). Damage is decided on that player's machine.</summary>
    RemotePlayerHit,
    DryFire,
    ReloadStarted,
    ReloadFinished,
    WeaponSwitched
}

/// <summary>
/// Something the presentation layer (VFX, audio, camera) should react to. Positions are ground
/// coordinates; add <see cref="Height"/> upward to get where it is drawn.
/// </summary>
public readonly record struct CombatEvent
{
    public CombatEventKind Kind { get; init; }
    public float X { get; init; }
    public float Y { get; init; }
    public float Height { get; init; }
    public float DirX { get; init; }
    public float DirY { get; init; }
    public float NormalX { get; init; }
    public float NormalY { get; init; }
    public string WeaponId { get; init; }
    public Npc? Npc { get; init; }
    /// <summary>Tile id struck, or -1 for a prop.</summary>
    public int TileId { get; init; }
    /// <summary>The local player fired it (camera kick, hit marker, NPC stimuli).</summary>
    public bool FromPlayer { get; init; }
    public int Damage { get; init; }
    /// <summary>Simulation id of the player who fired it; -1 for NPCs.</summary>
    public int OwnerPlayerId { get; init; }
    /// <summary>Fired by another machine's player and replayed here (LAN): show it, never act on it.</summary>
    public bool Remote { get; init; }

    public CombatEvent()
    {
        WeaponId = "";
        TileId = -1;
        OwnerPlayerId = -1;
    }
}
