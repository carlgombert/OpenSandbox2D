using OpenSandbox2D.Entities;

namespace OpenSandbox2D.Combat;

/// <summary>How a hit landed on a body, which decides its wounds.</summary>
public enum WoundKind : byte
{
    Bullet = 0,
    Blast = 1,
    Melee = 2
}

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
    WeaponSwitched,
    /// <summary>A bleeding actor dripped blood onto the ground.</summary>
    BleedDrip,
    /// <summary>A player's bullet struck a soft target (a chicken). <see cref="CombatEvent.TargetId"/> says which.</summary>
    SoftTargetHit,
    /// <summary>An explosive round or mortar detonated. X/Y = blast epicenter, Radius = blast radius.</summary>
    Explosion,
    /// <summary>A melee weapon swung. X/Y = swing origin, Dir = aim.</summary>
    MeleeSlash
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
    /// <summary>The local player hit (PlayerHit / PlayerKilled): their body takes the same gore as an NPC's.</summary>
    public Player? Player { get; init; }
    /// <summary>Tile id struck, or -1 for a prop.</summary>
    public int TileId { get; init; }
    /// <summary>The local player fired it (camera kick, hit marker, NPC stimuli).</summary>
    public bool FromPlayer { get; init; }
    public int Damage { get; init; }
    /// <summary>Simulation id of the player who fired it; -1 for NPCs.</summary>
    public int OwnerPlayerId { get; init; }
    /// <summary>NPC id of the shooter/attacker when fired by an NPC or Arena bot.</summary>
    public string? OwnerNpcId { get; init; }
    /// <summary>Fired by another machine's player and replayed here (LAN): show it, never act on it.</summary>
    public bool Remote { get; init; }
    /// <summary>
    /// A hit on the local player that was shown but not dealt (Arena LAN): another machine applies it.
    /// <see cref="Damage"/> still says what it would have dealt.
    /// </summary>
    public bool Deferred { get; init; }
    /// <summary>What kind of hit struck a body: a bullet (zone and point known), a blast, or a blade.</summary>
    public WoundKind Wound { get; init; }
    /// <summary>How far the bullet had flown when it struck, in pixels (range falloff of its gore).</summary>
    public float Traveled { get; init; }
    /// <summary>Anatomical zone struck on a body hit.</summary>
    public HitZone HitZone { get; init; }
    /// <summary>Part(s) newly severed or shredded by this hit.</summary>
    public DismemberedParts Severed { get; init; }
    /// <summary>True when a lethal headshot obliterated the head into gore chunks instead of launching it intact.</summary>
    public bool HeadPopped { get; init; }
    /// <summary>The severed limb burst apart instead of coming off whole (heavy rounds, close shotgun blasts).</summary>
    public bool LimbBurst { get; init; }
    /// <summary>True for a critical headshot against an NPC.</summary>
    public bool Critical { get; init; }
    /// <summary>South-facing 16×24 character sprite hit coordinates.</summary>
    public byte SpriteHitX { get; init; }
    public byte SpriteHitY { get; init; }
    public byte WoundSeverity { get; init; }
    /// <summary>True when a follow-up pellet struck an already-falling corpse (adds gore without double-killing).</summary>
    public bool PostMortem { get; init; }
    /// <summary>The <see cref="SoftTarget.Id"/> struck, for <see cref="CombatEventKind.SoftTargetHit"/>.</summary>
    public int TargetId { get; init; }
    /// <summary>Blast radius in world pixels for <see cref="CombatEventKind.Explosion"/>, or melee reach for <see cref="CombatEventKind.MeleeSlash"/>.</summary>
    public float Radius { get; init; }

    public CombatEvent()
    {
        WeaponId = "";
        TileId = -1;
        OwnerPlayerId = -1;
    }
}
