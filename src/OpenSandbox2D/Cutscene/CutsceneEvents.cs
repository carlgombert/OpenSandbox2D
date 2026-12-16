namespace OpenSandbox2D.Cutscene;

/// <summary>Side-effect events emitted by <see cref="CutsceneRunner"/> for the host scene/game to apply.</summary>
public abstract record CutsceneEvent;

public sealed record CutsceneMapEvent(string MapId, int? SpawnX, int? SpawnY) : CutsceneEvent;

public sealed record CutsceneSfxEvent(string SfxId, float Volume, float Pitch) : CutsceneEvent;

public sealed record CutsceneFlagEvent(string Flag, bool Value) : CutsceneEvent;

public sealed record CutsceneItemEvent(string ItemId, int Count) : CutsceneEvent;

public sealed record CutscenePlayerMoveEvent(float TileX, float TileY, string? Facing, bool Moving) : CutsceneEvent;

public sealed record CutsceneNpcMoveEvent(string NpcId, float TileX, float TileY, string? Facing, bool Moving) : CutsceneEvent;

public sealed record CutsceneTimeEvent(float Hour, int? Day, bool Next = false) : CutsceneEvent;

public sealed record CutsceneDialogueEvent(string DialogueId, string NpcId) : CutsceneEvent;

public sealed record CutsceneNpcGunEvent(string NpcId, bool Drawn, string? AimNpc, float? AimTileX, float? AimTileY) : CutsceneEvent;

public sealed record CutsceneShootEvent(string FromNpc, string TargetNpc, string? WeaponId, string Zone) : CutsceneEvent;

public sealed record CutsceneMusicEvent(float Volume, float FadeSeconds) : CutsceneEvent;

/// <summary>Live state of a cutscene-only walking character. Tile coords match NPC/player cutscene moves.</summary>
public sealed class CutsceneActorState
{
    public string ActorId { get; }
    public string SpriteId { get; }
    public float TileX { get; set; }
    public float TileY { get; set; }
    public string Facing { get; set; }
    public bool Moving { get; set; }
    /// <summary>The real NPC this actor plays; the world hides that NPC while the actor is on stage.</summary>
    public string? NpcId { get; init; }

    public CutsceneActorState(string actorId, string spriteId, float tileX, float tileY, string facing)
    {
        ActorId = actorId;
        SpriteId = spriteId;
        TileX = tileX;
        TileY = tileY;
        Facing = facing;
    }
}

/// <summary>Live render state of a cutscene-only sprite prop (e.g., train locomotive or coach).</summary>
public sealed class CutscenePropState
{
    public string ActorId { get; }
    public string SpriteId { get; }
    public float TileX { get; set; }
    public float TileY { get; set; }
    public bool FlipX { get; set; }
    public float SortOffsetY { get; set; }
    public float VelocityX { get; set; }
    public float VelocityY { get; set; }
    public bool EmitSmoke { get; set; }
    public float SmokeOffsetX { get; set; }
    public float SmokeOffsetY { get; set; }
    public int HeadlightDir { get; set; }

    public CutscenePropState(
        string actorId,
        string spriteId,
        float tileX,
        float tileY,
        bool flipX,
        float sortOffsetY,
        bool emitSmoke,
        float smokeOffsetX,
        float smokeOffsetY,
        int headlightDir)
    {
        ActorId = actorId;
        SpriteId = spriteId;
        TileX = tileX;
        TileY = tileY;
        FlipX = flipX;
        SortOffsetY = sortOffsetY;
        EmitSmoke = emitSmoke;
        SmokeOffsetX = smokeOffsetX;
        SmokeOffsetY = smokeOffsetY;
        HeadlightDir = headlightDir;
    }

    public float SpeedTilesPerSec => MathF.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
}

/// <summary>Currently displayed cutscene dialogue line.</summary>
public sealed record CutsceneLineState(
    string SpeakerId,
    string SpeakerName,
    string TextEn,
    string? Portrait);
