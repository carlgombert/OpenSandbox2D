using OpenSandbox2D.Rendering;
using OpenSandbox2D.Story;

namespace OpenSandbox2D.NpcAi;

/// <summary>
/// Host-observed snapshot of one player (solo = 1 entry, LAN = 2..4 entries). <see cref="HealthRatio"/> and
/// <see cref="WeaponId"/> (the weapon in hand, null when none) feed the neural militia's view of its target. Pure C#.
/// </summary>
public readonly record struct PlayerObservation(
    int PlayerId,
    string MapId,
    float X,
    float Y,
    float VelocityX = 0f,
    float VelocityY = 0f,
    Facing Facing = Facing.South,
    bool GunDrawn = false,
    float AimX = 0f,
    float AimY = 0f,
    string? TalkingToNpcId = null,
    bool WeaponEquipped = false,
    bool IsUnconscious = false,

    float HealthRatio = 1f,
    string? WeaponId = null);

public enum WorldStimulusKind
{
    Gunshot,
    BulletNearMiss,
    NpcDamaged,
    NpcKilled,
    PanicShout,
    DoorUsed
}

/// <summary>Discrete sensory event injected into the host NPC simulation for one frame.</summary>
public readonly record struct WorldStimulus(
    WorldStimulusKind Kind,
    string MapId,
    float X,
    float Y,
    float Radius,
    int SourcePlayerId = -1,
    string? SourceNpcId = null,
    float DirX = 0f,
    float DirY = 0f,
    int ContagionDepth = 0);

/// <summary>One-frame world state handed to <see cref="NpcWorld"/> by the host.</summary>
public readonly struct WorldPerceptionFrame
{
    public float Hour { get; init; }
    public int Day { get; init; }
    /// <summary>Outdoor daylight 0..1 (affects outdoor vision distance at night).</summary>
    public float Daylight { get; init; }
    public bool TrainsRunning { get; init; }
    public IReadOnlyList<PlayerObservation> Players { get; init; }
    public IReadOnlyList<WorldStimulus> Stimuli { get; init; }
    public IStoryState? Story { get; init; }

    public static WorldPerceptionFrame Create(
        float hour,
        IReadOnlyList<PlayerObservation>? players = null,
        IReadOnlyList<WorldStimulus>? stimuli = null,
        int day = 1,
        float daylight = 1f,
        bool trainsRunning = true,
        IStoryState? story = null) => new()
        {
            Hour = hour,
            Day = day,
            Daylight = Math.Clamp(daylight, 0f, 1f),
            TrainsRunning = trainsRunning,
            Players = players ?? Array.Empty<PlayerObservation>(),
            Stimuli = stimuli ?? Array.Empty<WorldStimulus>(),
            Story = story
        };
}

/// <summary>Emitted when an NPC walks through a door so the scene can play subtle nearby audio.</summary>
public readonly record struct NpcDoorEvent(string NpcId, string FromMapId, int DoorX, int DoorY, string ToMapId);
