namespace FreeTown.Net;

/// <summary>
/// Everything sent over the LAN game channel. Pure data; <see cref="NetCodec"/> turns them into bytes.
/// Positions are world pixels; maps are map ids; facing is <see cref="Rendering.Facing"/> as a byte.
/// </summary>
public abstract record NetMessage;

/// <summary>A look as four option ids (see Looks/PlayerAppearance).</summary>
public sealed record NetLook(string Haircut, string HairColor, string Outfit, string Skin);

/// <summary>Guest → host, first message after connecting.</summary>
public sealed record HelloMessage(int Version, NetLook Look) : NetMessage;

/// <summary>Host → guest: accepted, here is who you are and where the world is.</summary>
public sealed record WelcomeMessage(
    int NetId,
    int Day,
    float Hour,
    string MapId,
    int SpawnTileX,
    int SpawnTileY,
    IReadOnlyList<string> DeadNpcs,
    IReadOnlyList<RosterEntry> Roster) : NetMessage;

public sealed record RosterEntry(int NetId, NetLook Look);

/// <summary>Host → guest: refused (full, wrong version, not free play).</summary>
public sealed record RejectMessage(string Reason) : NetMessage;

/// <summary>Host → everyone: someone new is in town.</summary>
public sealed record PlayerJoinedMessage(int NetId, NetLook Look) : NetMessage;

/// <summary>Host → everyone: someone left.</summary>
public sealed record PlayerLeftMessage(int NetId) : NetMessage;

/// <summary>A player's avatar, sent by its owner and relayed by the host.</summary>
public sealed record PlayerStateMessage(
    int NetId,
    string MapId,
    float X,
    float Y,
    byte Facing,
    byte AnimFrame,
    bool Moving,
    bool GunDrawn,
    string WeaponId,
    float AimX,
    float AimY,
    int Health,
    string TalkingToNpcId) : NetMessage;

/// <summary>A player's gun went off. Every machine on that map replays the bullets.</summary>
public sealed record ShotMessage(
    int NetId,
    string MapId,
    float FootX,
    float FootY,
    float DirX,
    float DirY,
    string WeaponId) : NetMessage;

/// <summary>Guest → host: my bullet struck this NPC; the host applies the damage.</summary>
public sealed record NpcHitMessage(
    int NetId,
    string NpcId,
    int Damage,
    float Knockback,
    float DirX,
    float DirY,
    string WeaponId) : NetMessage;

/// <summary>Host → guests: an NPC fired at a ground point.</summary>
public sealed record NpcShotMessage(string NpcId, float TargetX, float TargetY, string WeaponId) : NetMessage;

/// <summary>One NPC as the host sees it.</summary>
public readonly record struct NpcState(
    string Id,
    string MapId,
    float X,
    float Y,
    byte Facing,
    byte AnimFrame,
    bool Moving,
    bool Alerted,
    int Health);

/// <summary>Host → guests: every NPC, several times a second.</summary>
public sealed record NpcSnapshotMessage(IReadOnlyList<NpcState> Npcs) : NetMessage;

/// <summary>Host → guests: world time.</summary>
public sealed record ClockMessage(int Day, float Hour) : NetMessage;
