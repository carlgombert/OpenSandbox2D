namespace OpenSandbox2D.Net;

/// <summary>
/// Everything sent over the LAN game channel. Pure data; <see cref="NetCodec"/> turns them into bytes.
/// Positions are world pixels; maps are map ids; facing is <see cref="Rendering.Facing"/> as a byte.
/// </summary>
public abstract record NetMessage;

/// <summary>A look as five option ids (see Looks/PlayerAppearance).</summary>
public sealed record NetLook(string Haircut, string HairColor, string Outfit, string Skin, string Headgear = "none");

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
    IReadOnlyList<RosterEntry> Roster,
    bool PoliceEnabled = true,
    int CalendarOffset = 0) : NetMessage;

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
    string TalkingToNpcId,
    byte Severed = 0) : NetMessage;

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
    string WeaponId,
    bool Headshot = false,
    byte Zone = 0,
    byte SpriteX = 8,
    byte SpriteY = 13,
    float Traveled = 0f) : NetMessage;

/// <summary>Host → guests: an NPC fired at a ground point.</summary>
public sealed record NpcShotMessage(string NpcId, float TargetX, float TargetY, string WeaponId) : NetMessage;

/// <summary>
/// What a guest needs to create an NPC the host spawned at runtime (a dispatched militia officer).
/// Only dynamic NPCs carry it; everyone else is already in the guest's npcs.json.
/// </summary>
public sealed record NpcSpawn(string NameEn, string SpriteId, string ColorKey, int MaxHealth, bool IsPolice, string WeaponId);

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
    int Health,
    NpcSpawn? Spawn = null,
    bool Siren = false,
    bool InBed = false,
    byte Severed = 0);

/// <summary>Host → guests: every NPC, several times a second.</summary>
public sealed record NpcSnapshotMessage(IReadOnlyList<NpcState> Npcs) : NetMessage;

/// <summary>Host → guests: world time and calendar offset.</summary>
public sealed record ClockMessage(int Day, float Hour, int CalendarOffset = 0) : NetMessage;

/// <summary>
/// Host → one guest: their wanted state, as the host's police system keeps it (Police/WantedState).
/// The guest copies it into its own state so the HUD, radar and sleep/train locks read it unchanged.
/// </summary>
public sealed record WantedMessage(
    int Stars,
    byte Phase,
    string TitleEn,
    bool Lethal,
    float StarFlash,
    float EvadeRemaining,
    float EvadeDuration,
    int WitnessCount,
    float WitnessProgress,
    float ArrestProgress,
    bool CanSurrender,
    int Fine,
    bool AnyOfficerHasLos,
    string LastKnownMapId,
    float LastKnownX,
    float LastKnownY) : NetMessage;

/// <summary>Host → one guest: a police event about them (stars, sirens, arrest). See Police/CrimeKind.cs.</summary>
public sealed record PoliceEventMessage(
    byte Kind,
    int Stars,
    string MapId,
    float X,
    float Y,
    int Fine,
    string NpcId,
    string TextEn) : NetMessage;

public enum PoliceRequestKind : byte
{
    /// <summary>The guest pressed Surrender.</summary>
    Surrender = 1,
    /// <summary>The guest died: the hospital clears the warrant.</summary>
    Died = 2,
    /// <summary>The guest changed clothes (the disguise rule).</summary>
    LookChanged = 3
}

/// <summary>Guest → host: something the guest did that the host's militia must hear about.</summary>
public sealed record PoliceRequestMessage(int NetId, PoliceRequestKind Kind) : NetMessage;

/// <summary>Guest → host: the guest went through a door (officers who saw it can follow).</summary>
public sealed record DoorUsedMessage(
    int NetId,
    string FromMapId,
    int DoorX,
    int DoorY,
    string ToMapId,
    int ArriveX,
    int ArriveY) : NetMessage;

/// <summary>Host → everyone: session rules changed (e.g. police turned on or off).</summary>
public sealed record SessionRulesMessage(bool PoliceEnabled) : NetMessage;

/// <summary>Player → host → everyone: a player changed their outfit, hair, or headgear.</summary>
public sealed record PlayerLookMessage(int NetId, NetLook Look) : NetMessage;

// ------------------------------------------------------------------ Arena LAN messages

public enum ArenaLobbyActionKind : byte
{
    Join = 1,
    Leave = 2,
    ToggleTeam = 3,
    ToggleReady = 4,
    UpdateLoadout = 5
}

public sealed record ArenaLobbyMemberNet(
    int NetId,
    string Name,
    byte Team,
    bool Ready,
    string LoadoutName,
    string PrimaryId,
    string SecondaryId,
    string PerkId,
    string OutfitId,
    string HeadgearId);

public sealed record ArenaCombatantNet(
    string Key,
    int NetId,
    string BotId,
    string Name,
    byte Team,
    string PrimaryId,
    string SecondaryId,
    string PerkId,
    string OutfitId,
    string HeadgearId,
    float SpawnX,
    float SpawnY);

public sealed record ArenaScoreRowNet(
    string Key,
    int Kills,
    int Deaths,
    int Assists,
    int Headshots,
    int BestStreak,
    int GunGameTier,
    bool Alive,
    int Health,
    int ArmorHp,
    int CurrentStreak = 0,
    byte StreakFlags = 0);

/// <summary>Guest → host: walk-in lobby action (join, leave, switch team, ready, loadout).</summary>
public sealed record ArenaLobbyActionMessage(
    int NetId,
    ArenaLobbyActionKind Kind,
    byte Value,
    string Name,
    string LoadoutName,
    string PrimaryId,
    string SecondaryId,
    string PerkId,
    string OutfitId,
    string HeadgearId) : NetMessage;

/// <summary>Host → everyone: authoritative Arena lobby config and walk-in roster.</summary>
public sealed record ArenaLobbySnapshotMessage(
    byte Mode,
    string MapId,
    int ScoreLimit,
    int TimeLimitSeconds,
    int BotCount,
    byte BotDifficulty,
    byte Lighting,
    byte WeaponRule,
    byte Flags,
    IReadOnlyList<ArenaLobbyMemberNet> Members,
    string ManhuntHunterKey = "") : NetMessage;

/// <summary>Host → lobby players: transition into the battleground map and begin the match.</summary>
public sealed record ArenaMatchStartMessage(
    byte Mode,
    string MapId,
    int ScoreLimit,
    int TimeLimitSeconds,
    int BotCount,
    byte BotDifficulty,
    byte Lighting,
    byte WeaponRule,
    byte Flags,
    int Seed,
    IReadOnlyList<ArenaCombatantNet> Combatants,
    string ManhuntHunterKey = "") : NetMessage;

/// <summary>Host → Arena players: periodic score/timer/vitality snapshot.</summary>
public sealed record ArenaMatchSnapshotMessage(
    byte Phase,
    float PhaseTimer,
    float TimeRemaining,
    int AlphaScore,
    int BravoScore,
    string WinnerHeadline,
    IReadOnlyList<ArenaScoreRowNet> Rows,
    int RoundNumber = 1,
    string RoundHeadline = "") : NetMessage;

/// <summary>Guest → host: my shot/melee/blast struck another player during an Arena match.</summary>
public sealed record ArenaPvpHitMessage(
    int AttackerNetId,
    int TargetNetId,
    int Damage,
    string WeaponId,
    bool Headshot,
    bool DirectImpact,
    byte Wound = 0,
    byte Zone = 0,
    byte SpriteX = 8,
    byte SpriteY = 13,
    float DirX = 0f,
    float DirY = 1f,
    float Traveled = 0f,
    float BlastT = 0f) : NetMessage;

/// <summary>Host → Arena players: confirmed kill event for kill feed, medals, killer cam, and Gun Game tiers.</summary>
public sealed record ArenaKillNoticeMessage(
    string KillerKey,
    string VictimKey,
    string WeaponId,
    bool Headshot,
    bool DirectImpact,
    int KillerHealth = -1,
    int KillerArmor = -1,
    int KillerMaxHealth = -1,
    int Placement = 0) : NetMessage;

/// <summary>Host → Arena players: respawn coordinates &amp; reset vitality/tier for a player.</summary>
public sealed record ArenaRespawnNoticeMessage(
    int TargetNetId,
    float X,
    float Y,
    int Health,
    int ArmorHp,
    int GunGameTier) : NetMessage;

/// <summary>
/// Guest → host: activate my highest ready killstreak. Host → Arena players: <see cref="CombatantKey"/>
/// (a player or a bot) just started <see cref="StreakKind"/> (UAV Recon, Heavy Flak Vest, Mortar Strike).
/// </summary>
public sealed record ArenaStreakCallMessage(
    int NetId,
    byte StreakKind,
    float TargetX,
    float TargetY,
    string CombatantKey = "") : NetMessage;

/// <summary>Host → Arena players: return everyone back to the Arena lobby after post-match.</summary>
public sealed record ArenaMatchReturnMessage() : NetMessage;

/// <summary>Host → Arena players: a Mortar Strike shell landed here (the host already dealt its damage).</summary>
public sealed record ArenaMortarImpactMessage(float X, float Y, float Radius) : NetMessage;

/// <summary>Host → guests: authoritative weather snapshot so every machine sees the same rain, wind, ground and lightning.</summary>
public sealed record WeatherSnapshotMessage(
    byte Kind,
    byte Target,
    float Blend,
    float Cloud,
    float Rain,
    float Snow,
    float Fog,
    float WindX,
    float WindY,
    float Gust,
    float Wetness,
    float Puddles,
    float SnowCover,
    float TemperatureC,
    int StrikeSerial,
    float StrikeDistance,
    int StrikeSeed) : NetMessage;

/// <summary>
/// Host → one Arena player: a hit on them the host confirmed. Their own machine puts the wound, the lost limbs
/// and the fall on their body (it alone knows how hurt each limb already is); <see cref="HealthAfter"/> is the host's.
/// </summary>
public sealed record ArenaPvpWoundMessage(
    int TargetNetId,
    int Damage,
    int HealthAfter,
    byte Wound,
    byte Zone,
    byte SpriteX,
    byte SpriteY,
    float DirX,
    float DirY,
    string WeaponId,
    float Traveled,
    float BlastT,
    bool Direct) : NetMessage;
