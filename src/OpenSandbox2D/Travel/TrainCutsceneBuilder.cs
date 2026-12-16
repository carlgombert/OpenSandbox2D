using OpenSandbox2D.Cutscene;

namespace OpenSandbox2D.Travel;

/// <summary>
/// Builds the train departure + arrival cutscene for any pair of stations and any consist
/// (the 6:40 local, the Moscow Express). Pure C#: testable without MonoGame.
/// </summary>
public static class TrainCutsceneBuilder
{
    public const string LocoActorId = "train_loco";
    public const string Coach1ActorId = "train_coach_1";
    public const string Coach2ActorId = "train_coach_2";

    public const string LocoEastSprite = "train_loco_east";
    public const string LocoWestSprite = "train_loco_west";
    public const string CoachSprite = "train_coach";

    public const float PlatformCameraY = 7.5f;
    public const float DepartureDurationSeconds = 4.2f;
    public const float ArrivalDurationSeconds = 4.4f;
    /// <summary>Run length the base durations were tuned for (the 3-car local).</summary>
    private const float BaseRunTiles = 26f;

    /// <summary>The local train ("The 6:40").</summary>
    public static CutsceneScript Build(StationDef from, StationDef to) => Build(from, to, TrainDef.Local);

    public static CutsceneScript Build(StationDef from, StationDef to, TrainDef train)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        ArgumentNullException.ThrowIfNull(train);

        var goingEast = to.LineOrder >= from.LineOrder;
        var dir = goingEast ? 1f : -1f;
        var locoSprite = goingEast ? train.LocoEastSprite : train.LocoWestSprite;
        var smokeOffsetX = goingEast ? train.SmokeOffsetX : -train.SmokeOffsetX - 1f;
        var smokeOffsetY = train.SmokeOffsetY;
        var headlightDir = goingEast ? 1 : -1;
        var run = train.OffscreenRunTiles;
        // Longer consists cover more ground: stretch the runs a little so they do not look faster.
        var stretch = MathF.Sqrt(run / BaseRunTiles);
        var departure = DepartureDurationSeconds * stretch;
        var arrival = ArrivalDurationSeconds * stretch;

        // Car positions along the rail, relative to the platform centre (first coach at the centre).
        var offsets = new List<(string Actor, string Sprite, float Offset, bool Loco)>
        {
            (LocoActorId, locoSprite, dir * train.LocoToCoachTiles, true)
        };
        for (var i = 0; i < train.CoachCount; i++)
            offsets.Add((train.CoachActorId(i), train.CoachSprite, -dir * i * train.CoachToCoachTiles, false));

        var fromName = from.NameEn.ToUpperInvariant();
        var toName = to.NameEn.ToUpperInvariant();
        var trainName = train.NameEn.ToUpperInvariant();

        CutsceneStep Spawn((string Actor, string Sprite, float Offset, bool Loco) car, float x, float railY) =>
            car.Loco
                ? new SpawnPropStep(car.Actor, car.Sprite, x, railY, EmitSmoke: true, SmokeOffsetX: smokeOffsetX,
                    SmokeOffsetY: smokeOffsetY, HeadlightDir: headlightDir)
                : new SpawnPropStep(car.Actor, car.Sprite, x, railY);

        var steps = new List<CutsceneStep>
        {
            // --- Transition into origin station platform
            new FadeStep(1f, 0.25f),
            new LoadMapStep(from.CutsceneMapId, HidePlayer: true),
            new CameraStep(from.PlatformX, PlatformCameraY, DurationSeconds: 0f)
        };
        steps.AddRange(offsets.Select(c => Spawn(c, from.PlatformX + c.Offset, from.RailY)));
        steps.AddRange(new CutsceneStep[]
        {
            new BannerStep($"DEPARTING {fromName}", $"{trainName} TO {toName}"),

            // --- Hold briefly at origin platform, blow the horn
            new FadeStep(0f, 0.4f),
            new WaitStep(0.6f),
            new PlaySfxStep("train_horn", Volume: 0.9f, Pitch: train.HornPitch),
            new WaitStep(0.35f)
        });

        // --- Accelerate slowly out of origin station, fading to black as the tail clears
        var departMoves = offsets
            .Select(c => (CutsceneStep)new MovePropStep(c.Actor, from.PlatformX + c.Offset + dir * run, from.RailY,
                departure, CutsceneEase.EaseIn))
            .ToList();
        departMoves.Add(new SequenceStep(new CutsceneStep[]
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
        }));
        departMoves.Add(new SequenceStep(new CutsceneStep[]
        {
            new WaitStep(departure - 0.55f),
            new FadeStep(1f, 0.55f)
        }));
        steps.Add(new ParallelStep(departMoves));

        // --- Switch to destination station while faded to black
        steps.Add(new BannerStep(""));
        steps.Add(new LoadMapStep(to.CutsceneMapId, to.ArriveX, to.ArriveY, HidePlayer: true));
        steps.Add(new CameraStep(to.PlatformX, PlatformCameraY, DurationSeconds: 0f));
        steps.AddRange(offsets.Select(c => Spawn(c, to.PlatformX + c.Offset - dir * run, to.RailY)));
        steps.Add(new BannerStep($"ARRIVING AT {toName}", $"FROM {fromName}"));

        // --- Fade in and brake slowly into the destination platform
        var arriveMoves = new List<CutsceneStep> { new FadeStep(0f, 0.5f) };
        arriveMoves.AddRange(offsets.Select(c =>
            (CutsceneStep)new MovePropStep(c.Actor, to.PlatformX + c.Offset, to.RailY, arrival, CutsceneEase.EaseOut)));
        arriveMoves.Add(new SequenceStep(new CutsceneStep[]
        {
            new WaitStep(0.35f),
            new PlaySfxStep("train_chug", Volume: 0.8f, Pitch: 0.04f),
            new WaitStep(0.65f),
            new PlaySfxStep("train_chug", Volume: 0.72f, Pitch: -0.04f),
            new WaitStep(0.8f),
            new PlaySfxStep("train_chug", Volume: 0.6f, Pitch: -0.14f),
            new WaitStep(MathF.Max(0.55f, arrival - 2.15f)),
            new PlaySfxStep("train_brake", Volume: 0.85f)
        }));
        steps.Add(new ParallelStep(arriveMoves));

        // --- Disembark onto the destination platform
        steps.AddRange(new CutsceneStep[]
        {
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
        });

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
