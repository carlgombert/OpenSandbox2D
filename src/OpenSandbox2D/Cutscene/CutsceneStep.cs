namespace OpenSandbox2D.Cutscene;

public enum CutsceneEase
{
    Linear,
    EaseIn,
    EaseOut,
    Smooth
}

public static class CutsceneEaseMath
{
    public static float Eval(CutsceneEase ease, float t)
    {
        var c = Math.Clamp(t, 0f, 1f);
        return ease switch
        {
            CutsceneEase.EaseIn => c * c * c * 0.55f + c * c * 0.45f,
            CutsceneEase.EaseOut => 1f - MathF.Pow(1f - c, 2.6f),
            CutsceneEase.Smooth => c * c * (3f - 2f * c),
            _ => c
        };
    }
}

/// <summary>One atomic or composite instruction inside a <see cref="CutsceneScript"/>.</summary>
public abstract record CutsceneStep;

public sealed record LoadMapStep(
    string MapId,
    int? SpawnX = null,
    int? SpawnY = null,
    bool? HidePlayer = null) : CutsceneStep;

public sealed record CameraStep(
    float TileX,
    float TileY,
    float DurationSeconds = 0f,
    CutsceneEase Ease = CutsceneEase.Smooth) : CutsceneStep;

public sealed record ReleaseCameraStep : CutsceneStep;

public sealed record FadeStep(
    float TargetAlpha,
    float DurationSeconds) : CutsceneStep;

public sealed record WaitStep(float DurationSeconds) : CutsceneStep;

/// <summary>Shakes a cutscene camera (pixels of jitter, easing out over the duration). Does not block.</summary>
public sealed record ShakeStep(float Intensity, float DurationSeconds) : CutsceneStep;

/// <summary>A full-screen flash of a palette colour that fades out over the duration. Does not block.</summary>
public sealed record FlashStep(string Color, float Alpha, float DurationSeconds) : CutsceneStep;

/// <summary>
/// Shows a cinematic title/subtitle caption on the letterbox overlay.
/// Pass an empty <paramref name="Title"/> to clear. If <paramref name="DurationSeconds"/> &gt; 0,
/// holds for that time and clears automatically.
/// </summary>
public sealed record BannerStep(
    string Title,
    string? Subtitle = null,
    float DurationSeconds = 0f) : CutsceneStep;

/// <summary>
/// Displays a cutscene line in the dialogue box. If <paramref name="SpeakerId"/> is dead and a fallback
/// is defined, the fallback speaker/line is shown instead (per docs/story.md).
/// </summary>
public sealed record SayStep(
    string SpeakerId,
    string SpeakerName,
    string TextEn,
    string? Portrait = null,
    float AutoSeconds = 0f,
    string? FallbackSpeakerId = null,
    string? FallbackSpeakerName = null,
    string? FallbackTextEn = null,
    string? FallbackPortrait = null) : CutsceneStep;

/// <summary>Spawns a cutscene-only world sprite (e.g., train car, prop) anchored at bottom-center.</summary>
public sealed record SpawnPropStep(
    string ActorId,
    string SpriteId,
    float TileX,
    float TileY,
    bool FlipX = false,
    float SortOffsetY = 0f,
    bool EmitSmoke = false,
    float SmokeOffsetX = 0f,
    float SmokeOffsetY = 0f,
    int HeadlightDir = 0) : CutsceneStep;

public sealed record MovePropStep(
    string ActorId,
    float ToTileX,
    float ToTileY,
    float DurationSeconds,
    CutsceneEase Ease = CutsceneEase.Linear,
    bool DespawnAtEnd = false) : CutsceneStep;

public sealed record DespawnPropStep(string ActorId) : CutsceneStep;

public sealed record HidePlayerStep(bool Hidden) : CutsceneStep;

public sealed record MovePlayerStep(
    float ToTileX,
    float ToTileY,
    float DurationSeconds = -1f,
    string? Facing = null,
    float? FromTileX = null,
    float? FromTileY = null,
    string? Pace = null,
    bool Direct = false) : CutsceneStep;

public sealed record MoveNpcStep(
    string NpcId,
    float ToTileX,
    float ToTileY,
    float DurationSeconds = -1f,
    string? Facing = null,
    string? Pace = null,
    bool Direct = false) : CutsceneStep;

public sealed record PlaySfxStep(
    string SfxId,
    float Volume = 1f,
    float Pitch = 0f) : CutsceneStep;

public sealed record SetFlagStep(string Flag, bool Value = true) : CutsceneStep;

/// <summary>
/// <c>npc_gun</c>: an armed NPC (an encounter fighter, by member id) draws or holsters their own gun and points it at
/// another NPC (<see cref="AimNpc"/>) or a tile. The gun stays where it is put until the fight takes over.
/// </summary>
public sealed record NpcGunStep(string NpcId, bool Drawn, string? AimNpc = null, float? AimTileX = null, float? AimTileY = null) : CutsceneStep;

/// <summary>
/// <c>shoot</c>: a scripted shot. <see cref="FromNpc"/> fires <see cref="WeaponId"/> (their own gun when null) and
/// <see cref="TargetNpc"/> dies whoever they are, losing <see cref="Zone"/> (head, torso, leftArm...). Muzzle flash,
/// sound and gore are the combat system's own. A skip does not replay it: a story death rule lays the body.
/// </summary>
public sealed record ShootStep(string FromNpc, string TargetNpc, string? WeaponId = null, string Zone = "head") : CutsceneStep;

/// <summary><c>music</c>: bring the recorded songs (content/data/music.json) to <see cref="Volume"/> (0–1) over
/// <see cref="FadeSeconds"/>; fade 0 is a hard cut. The level goes back to full when the cutscene ends.</summary>
public sealed record MusicStep(float Volume, float FadeSeconds = 1f) : CutsceneStep;

/// <summary>Jumps the world clock (and the light) so each shot can have its own time of day.</summary>
/// <summary>
/// Jumps the clock. <c>Next</c>: the next time the clock reads <c>Hour</c> (tomorrow, if that hour has passed today).
/// </summary>
public sealed record SetTimeStep(float Hour, int? Day = null, bool Next = false) : CutsceneStep;

/// <summary>Turns the player in place.</summary>
public sealed record FacePlayerStep(string Facing) : CutsceneStep;

/// <summary>Changes a live prop: smoke on/off, headlight direction.</summary>
public sealed record SetPropStep(string ActorId, bool? EmitSmoke = null, int? HeadlightDir = null) : CutsceneStep;

/// <summary>
/// Spawns a cutscene-only walking character from a character sheet (e.g. "npc_barbu"). Actors let a
/// scene stage people who are not on this map right now; they vanish when the cutscene ends.
/// </summary>
public sealed record SpawnActorStep(
    string ActorId,
    string SpriteId,
    float TileX,
    float TileY,
    string Facing = "south",
    string? StandsInFor = null) : CutsceneStep;

public sealed record MoveActorStep(
    string ActorId,
    float ToTileX,
    float ToTileY,
    float DurationSeconds = -1f,
    string? Facing = null,
    bool DespawnAtEnd = false,
    string? Pace = null,
    bool Direct = false) : CutsceneStep;

public sealed record FaceActorStep(string ActorId, string Facing) : CutsceneStep;

public sealed record DespawnActorStep(string ActorId) : CutsceneStep;

/// <summary>
/// Opens a branching dialogue graph (content/dialogue/{DialogueId}.json) with the given NPC's name and
/// portrait, and waits until the player closes it. Choices inside should only set flavour flags:
/// anything the story depends on belongs in cutscene steps, which a skip still applies.
/// </summary>
public sealed record DialogueStep(string DialogueId, string NpcId) : CutsceneStep;

public sealed record GiveItemStep(string ItemId, int Count = 1) : CutsceneStep;

public sealed record SequenceStep(IReadOnlyList<CutsceneStep> Steps) : CutsceneStep;

/// <summary>
/// Runs <paramref name="Steps"/> when the story flag reads <paramref name="Value"/> at the moment the step is reached
/// (so a choice made in an earlier <see cref="DialogueStep"/> can change what follows), else <paramref name="Else"/>.
/// </summary>
public sealed record IfFlagStep(string Flag, bool Value, IReadOnlyList<CutsceneStep> Steps, IReadOnlyList<CutsceneStep> Else) : CutsceneStep;

public sealed record ParallelStep(IReadOnlyList<CutsceneStep> Branches) : CutsceneStep;

public sealed class CutsceneScript
{
    public string Id { get; }
    public IReadOnlyList<CutsceneStep> Steps { get; }
    public bool Skippable { get; }
    public bool ShowLetterbox { get; }

    public CutsceneScript(
        string id,
        IReadOnlyList<CutsceneStep> steps,
        bool skippable = true,
        bool showLetterbox = true)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Cutscene id is required.", nameof(id));
        Id = id;
        Steps = steps ?? throw new ArgumentNullException(nameof(steps));
        Skippable = skippable;
        ShowLetterbox = showLetterbox;
    }
}
