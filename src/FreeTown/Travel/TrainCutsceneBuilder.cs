using FreeTown.Cutscene;

namespace FreeTown.Travel;

/// <summary>
/// Builds the Soviet 6:40 diesel train departure + arrival cutscene for any pair of stations.
/// Pure C#: testable without MonoGame.
/// </summary>
public static class TrainCutsceneBuilder
{
    public const string LocoActorId = "train_loco";
    public const string Coach1ActorId = "train_coach_1";
    public const string Coach2ActorId = "train_coach_2";

    public const string LocoEastSprite = "train_loco_east";
    public const string LocoWestSprite = "train_loco_west";
    public const string CoachSprite = "train_coach";

    /// <summary>Center-to-center tile distance between locomotive (112px) and first coach (104px) with 2px coupler overlap.</summary>
    public const float LocoToCoachOffset = 6.625f;
    /// <summary>Center-to-center tile distance between consecutive coaches (104px) with 2px coupler overlap.</summary>
    public const float CoachToCoachOffset = 6.375f;
    /// <summary>Tiles traveled to clear the 30-tile viewport completely.</summary>
    public const float OffscreenRunTiles = 26f;

    public const float PlatformCameraY = 7.5f;
    public const float DepartureDurationSeconds = 4.2f;
    public const float ArrivalDurationSeconds = 4.4f;

    public static CutsceneScript Build(StationDef from, StationDef to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);

        var goingEast = to.LineOrder >= from.LineOrder;
        var dir = goingEast ? 1f : -1f;
        var locoSprite = goingEast ? LocoEastSprite : LocoWestSprite;
        var smokeOffsetX = goingEast ? -12f : 11f;
        const float smokeOffsetY = -44f;
        var headlightDir = goingEast ? 1 : -1;

        var fromLocoX = from.PlatformX + dir * LocoToCoachOffset;
        var fromCoach1X = from.PlatformX;
        var fromCoach2X = from.PlatformX - dir * CoachToCoachOffset;

        var toLocoX = to.PlatformX + dir * LocoToCoachOffset;
        var toCoach1X = to.PlatformX;
        var toCoach2X = to.PlatformX - dir * CoachToCoachOffset;

        var fromName = from.NameEn.ToUpperInvariant();
        var toName = to.NameEn.ToUpperInvariant();

        var steps = new List<CutsceneStep>
        {
            // --- Transition into origin station platform
            new FadeStep(1f, 0.25f),
            new LoadMapStep(from.CutsceneMapId, HidePlayer: true),
            new CameraStep(from.PlatformX, PlatformCameraY, DurationSeconds: 0f),
            new SpawnPropStep(LocoActorId, locoSprite, fromLocoX, from.RailY, EmitSmoke: true, SmokeOffsetX: smokeOffsetX, SmokeOffsetY: smokeOffsetY, HeadlightDir: headlightDir),
            new SpawnPropStep(Coach1ActorId, CoachSprite, fromCoach1X, from.RailY),
            new SpawnPropStep(Coach2ActorId, CoachSprite, fromCoach2X, from.RailY),
            new BannerStep($"DEPARTING {fromName}", $"THE 6:40 TO {toName}"),

            // --- Hold briefly at origin platform, blow Soviet diesel horn
            new FadeStep(0f, 0.4f),
            new WaitStep(0.6f),
            new PlaySfxStep("train_horn", Volume: 0.9f),
            new WaitStep(0.35f),

            // --- Accelerate slowly out of origin station, fading to black as the tail clears
            new ParallelStep(new CutsceneStep[]
            {
                new MovePropStep(LocoActorId, fromLocoX + dir * OffscreenRunTiles, from.RailY, DepartureDurationSeconds, CutsceneEase.EaseIn),
                new MovePropStep(Coach1ActorId, fromCoach1X + dir * OffscreenRunTiles, from.RailY, DepartureDurationSeconds, CutsceneEase.EaseIn),
                new MovePropStep(Coach2ActorId, fromCoach2X + dir * OffscreenRunTiles, from.RailY, DepartureDurationSeconds, CutsceneEase.EaseIn),
                new SequenceStep(new CutsceneStep[]
                {
                    new WaitStep(0.25f),
                    new PlaySfxStep("train_chug", Volume: 0.6f, Pitch: -0.2f),
                    new WaitStep(0.95f),
                    new PlaySfxStep("train_chug", Volume: 0.72f, Pitch: -0.12f),
                    new WaitStep(0.78f),
                    new PlaySfxStep("train_chug", Volume: 0.8f, Pitch: -0.04f),
                    new WaitStep(0.62f),
                    new PlaySfxStep("train_chug", Volume: 0.82f, Pitch: 0.02f),
                    new WaitStep(0.52f),
                    new PlaySfxStep("train_chug", Volume: 0.68f, Pitch: 0.06f)
                }),
                new SequenceStep(new CutsceneStep[]
                {
                    new WaitStep(DepartureDurationSeconds - 0.55f),
                    new FadeStep(1f, 0.55f)
                })
            }),

            // --- Switch to destination station while faded to black
            new BannerStep(""),
            new LoadMapStep(to.CutsceneMapId, to.ArriveX, to.ArriveY, HidePlayer: true),
            new CameraStep(to.PlatformX, PlatformCameraY, DurationSeconds: 0f),
            new SpawnPropStep(LocoActorId, locoSprite, toLocoX - dir * OffscreenRunTiles, to.RailY, EmitSmoke: true, SmokeOffsetX: smokeOffsetX, SmokeOffsetY: smokeOffsetY, HeadlightDir: headlightDir),
            new SpawnPropStep(Coach1ActorId, CoachSprite, toCoach1X - dir * OffscreenRunTiles, to.RailY),
            new SpawnPropStep(Coach2ActorId, CoachSprite, toCoach2X - dir * OffscreenRunTiles, to.RailY),
            new BannerStep($"ARRIVING AT {toName}", $"FROM {fromName}"),

            // --- Fade in and brake slowly into the destination platform
            new ParallelStep(new CutsceneStep[]
            {
                new FadeStep(0f, 0.5f),
                new MovePropStep(LocoActorId, toLocoX, to.RailY, ArrivalDurationSeconds, CutsceneEase.EaseOut),
                new MovePropStep(Coach1ActorId, toCoach1X, to.RailY, ArrivalDurationSeconds, CutsceneEase.EaseOut),
                new MovePropStep(Coach2ActorId, toCoach2X, to.RailY, ArrivalDurationSeconds, CutsceneEase.EaseOut),
                new SequenceStep(new CutsceneStep[]
                {
                    new WaitStep(0.35f),
                    new PlaySfxStep("train_chug", Volume: 0.8f, Pitch: 0.04f),
                    new WaitStep(0.65f),
                    new PlaySfxStep("train_chug", Volume: 0.72f, Pitch: -0.04f),
                    new WaitStep(0.8f),
                    new PlaySfxStep("train_chug", Volume: 0.6f, Pitch: -0.14f),
                    new WaitStep(0.55f),
                    new PlaySfxStep("train_brake", Volume: 0.85f)
                })
            }),

            // --- Disembark onto the destination platform
            new WaitStep(0.4f),
            new BannerStep(""),
            new HidePlayerStep(false),
            new MovePlayerStep(
                ToTileX: to.ArriveX,
                ToTileY: to.ArriveY,
                DurationSeconds: 0.55f,
                Facing: "south",
                FromTileX: to.ArriveX,
                FromTileY: Math.Min(to.ArriveY, 7.25f)),
            new WaitStep(0.15f),
            new ReleaseCameraStep()
        };

        // If a station ever specifies a different final indoor ArriveMapId than its outdoor CutsceneMapId,
        // transition into it cleanly at the end (skipped or completed).
        if (!string.Equals(to.ArriveMapId, to.CutsceneMapId, StringComparison.OrdinalIgnoreCase))
        {
            steps.Add(new FadeStep(1f, 0.25f));
            steps.Add(new LoadMapStep(to.ArriveMapId, to.ArriveX, to.ArriveY, HidePlayer: false));
            steps.Add(new FadeStep(0f, 0.25f));
        }

        return new CutsceneScript(
            $"train_{from.Id}_to_{to.Id}",
            steps,
            skippable: true,
            showLetterbox: true);
    }
}
