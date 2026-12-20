using OpenSandbox2D.Arena;
using OpenSandbox2D.Core;
using OpenSandbox2D.Scenes;

namespace OpenSandbox2D;

/// <summary>
/// Records every real arena match the local player fights (solo, LAN host or LAN guest) to
/// <c>recordings/arena/</c> in the user data folder, as training data for the neural bots.
/// Battle Royale matches are written to <c>recordings/arena_royale/</c> instead, apart from the training data.
/// Harness-staged matches are not recorded.
/// </summary>
public partial class Game1
{
    private ArenaRecordingStore? _arenaRecordings;
    private ArenaRecordingStore? _royaleRecordings;
    private ArenaRecorder? _arenaRecorder;
    private ArenaMatchState? _arenaRecordedMatch;
    private bool _arenaRecordNextMatch;
    private bool _arenaRecordedMap;
    private IReadOnlyList<OpenSandbox2D.World.WorldSolidBox>? _arenaRecordedSolids;

    /// <summary>Marks the match about to start as one to record (called by the host and guest start paths).</summary>
    private void RequestArenaRecording() => _arenaRecordNextMatch = true;

    private void TickArenaRecording(float dt, in PlayerIntent intent, WorldScene world)
    {
        if (_arenaMatch is null || _arenaRecordings is null)
            return;

        if (_arenaRecordNextMatch && !ReferenceEquals(_arenaRecordedMatch, _arenaMatch))
            BeginArenaRecording(_arenaMatch);
        if (_arenaRecorder is null || !ReferenceEquals(_arenaRecordedMatch, _arenaMatch))
            return;

        if (_arenaMatch.Phase == ArenaMatchPhase.PostMatch)
        {
            // The winning kill ends the match at once: keep its events (kill, match ended) before closing.
            RecordArenaEvents();
            StopArenaRecording("matchEnded");
            return;
        }

        RecordArenaGeometry(world);

        var gun = world.Combat.System.Gun;
        bool melee = gun?.Weapon.IsMelee ?? true;
        var local = new ArenaLocalSample(
            gun?.Weapon.Id,
            gun is null || melee ? 0 : gun.Ammo,
            gun is null || melee ? 0 : gun.Weapon.MagazineSize,
            !melee && gun!.IsReloading,
            world.Combat.GunDrawn,
            ArenaBodySample.From(world.Player.BodyDamage));
        var input = new ArenaInputSample(
            intent.MoveX, intent.MoveY, world.Combat.AimX, world.Combat.AimY, intent.Fire, intent.Reload,
            intent.WeaponSlot, intent.HotbarScroll, intent.QuickMelee, intent.ActivateStreak, intent.Sprint);

        _arenaRecorder.Tick(dt, _arenaMatch, input, local, BotBodySample);
        ReportArenaRecorderFault();
    }

    /// <summary>Walls and prop hitboxes once the battleground is loaded; the hitboxes again if they ever change.</summary>
    private void RecordArenaGeometry(WorldScene world)
    {
        if (_arenaRecorder is null || _arenaMatch is null || world.Map.Id != _arenaMatch.Config.MapId)
            return;
        if (!_arenaRecordedMap)
        {
            _arenaRecorder.RecordMap(ArenaMapGeometry.Capture(world.Map));
            _arenaRecordedMap = true;
            _arenaRecordedSolids = world.Map.SolidBoxes;
        }
        else if (!ReferenceEquals(_arenaRecordedSolids, world.Map.SolidBoxes))
        {
            _arenaRecorder.RecordSolids(ArenaMapGeometry.SolidsOf(world.Map.SolidBoxes));
            _arenaRecordedSolids = world.Map.SolidBoxes;
        }
    }

    private ArenaBodySample? BotBodySample(string botId)
    {
        foreach (var npc in _arenaBotNpcs)
        {
            if (npc.Id == botId)
                return ArenaBodySample.From(npc.BodyDamage);
        }
        return null;
    }

    private void BeginArenaRecording(ArenaMatchState match)
    {
        StopArenaRecording("replaced");
        _arenaRecordNextMatch = false;
        _arenaRecordedMatch = match;
        _arenaRecordedMap = false;
        _arenaRecordedSolids = null;

        var store = match.Config.IsBattleRoyale ? _royaleRecordings! : _arenaRecordings!;
        var writer = store.TryCreate(match.Config, DateTime.Now, out string pathOrReason);
        if (writer is null)
        {
            _log.Info($"Arena recording off for this match: {pathOrReason}");
            return;
        }

        string role = IsLanGuest ? "guest" : IsLanHost ? "host" : "solo";
        string localKey = match.FindPlayer(LocalArenaSimId)?.Key ?? "";
        _arenaRecorder = new ArenaRecorder(writer);
        _arenaRecorder.Begin(match, role, localKey, DateTime.UtcNow);
        _log.Info($"Arena recording: {pathOrReason}");
    }

    private void RecordArenaEvents()
    {
        if (_arenaRecorder is not null && ReferenceEquals(_arenaRecordedMatch, _arenaMatch) && _arenaMatch is not null)
            _arenaRecorder.RecordEvents(_arenaMatch.Events);
    }

    private void RecordArenaShot(string shooterKey, float x, float y, string weaponId) =>
        _arenaRecorder?.RecordShot(shooterKey, x, y, weaponId);

    /// <summary>Closes the current recording with an end line. Safe to call when nothing is recording.</summary>
    private void StopArenaRecording(string reason)
    {
        if (_arenaRecorder is null)
            return;
        _arenaRecorder.End(reason, _arenaRecordedMatch);
        ReportArenaRecorderFault();
        _arenaRecorder.Dispose();
        _arenaRecorder = null;
        _arenaRecordedMatch = null;
    }

    private void ReportArenaRecorderFault()
    {
        if (_arenaRecorder?.Fault is not { } fault)
            return;
        _log.Error($"Arena recording stopped: {fault.Message}");
        _arenaRecorder.Dispose();
        _arenaRecorder = null;
    }
}
