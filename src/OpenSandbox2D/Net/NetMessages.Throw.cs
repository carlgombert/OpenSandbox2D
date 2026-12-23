namespace OpenSandbox2D.Net;

/// <summary>What a settled throwable became, in <see cref="ThrowSettleMessage"/>.</summary>
public enum ThrowSettleKind : byte
{
    /// <summary>Lies loose at the point (a prop), or a body lying there.</summary>
    Rest = 0,
    /// <summary>Turned back into what it was on the owner's machine (a pickup, a running chicken): remove the copy.</summary>
    Gone = 1,
    /// <summary>Smashed at the point.</summary>
    Broke = 2
}

/// <summary>
/// Someone lifted a throwable (player → host → everyone; the host's own NPCs too). <paramref name="ClaimKey"/> names
/// the thing itself (<c>prop:id@x,y</c>, <c>body:npcId</c>, <c>obj:objectId</c>) so the host can refuse a second
/// grab. <paramref name="HolderNpcId"/> empty: the sender's player holds it.
/// </summary>
public sealed record ThrowHoldMessage(
    int SenderNetId,
    string MapId,
    string ObjectId,
    string ClaimKey,
    byte Source,
    string Key,
    string DefId,
    string Variant,
    int Count,
    float X,
    float Y,
    string HolderNpcId = "") : NetMessage;

/// <summary>The holder let go with a velocity (player → host → everyone). Every machine flies its own copy.</summary>
public sealed record ThrowLaunchMessage(
    int SenderNetId,
    string MapId,
    string ObjectId,
    float X,
    float Y,
    float Z,
    float Vx,
    float Vy,
    float Vz,
    float Spin) : NetMessage;

/// <summary>
/// Where a held or thrown thing ended, from the machine that owns it (its holder or thrower; the host for a forced
/// drop). Carries the object's identity so a copy that broke early can be put back.
/// </summary>
public sealed record ThrowSettleMessage(
    int SenderNetId,
    string MapId,
    string ObjectId,
    ThrowSettleKind Kind,
    byte Source,
    string Key,
    string DefId,
    string Variant,
    float X,
    float Y) : NetMessage;

/// <summary>Host → one guest: someone else already holds what you grabbed; put it back.</summary>
public sealed record ThrowDeniedMessage(string MapId, string ObjectId) : NetMessage;

/// <summary>Guest → host: the guest's throw struck a town NPC; the host applies it and charges the guest.</summary>
public sealed record ThrowHitMessage(
    int SenderNetId,
    string MapId,
    string NpcId,
    int Damage,
    float Knockback,
    float Knockdown,
    float DirX,
    float DirY) : NetMessage;
