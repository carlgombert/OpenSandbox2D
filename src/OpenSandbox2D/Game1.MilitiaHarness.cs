using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Police;
using OpenSandbox2D.Scenes;

namespace OpenSandbox2D;

/// <summary>
/// Screenshot harness stage for the 5-star militia (<c>--ui militia@secs</c>): wanted at five stars where the
/// player stands, then the police and NPC world tick for <c>secs</c> seconds (default 8) with the player in the
/// perception frame, so Spetsnaz units arrive and the neural policy gets to act before the frame is taken.
/// </summary>
public partial class Game1
{
    private void StageHarnessMilitia(WorldScene world, string ui)
    {
        var seconds = 8f;
        var at = ui.IndexOf('@');
        if (at >= 0 && float.TryParse(ui[(at + 1)..], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var s))
            seconds = Math.Clamp(s, 0f, 60f);

        _police.Enabled = true;
        var p = world.Player;
        p.SetPosition(_harness.CenterX - Player.BodyWidth * 0.5f, _harness.CenterY - Player.BodyHeight * 0.5f);
        _police.SetWantedStars(p.PlayerId, PoliceConfig.MaxStars, world.Map.Id, _harness.CenterX, _harness.CenterY, _npcWorld);

        const float step = 1f / 30f;
        var shots = 0;
        for (var t = 0f; t < seconds; t += step)
        {
            _playerObsBuf[0] = new PlayerObservation(
                PlayerId: p.PlayerId,
                MapId: world.Map.Id,
                X: p.X,
                Y: p.Y,
                VelocityX: 0f,
                VelocityY: 0f,
                Facing: p.Facing,
                GunDrawn: false,
                AimX: 0f,
                AimY: 0f,
                TalkingToNpcId: null,
                WeaponEquipped: false,
                IsUnconscious: p.IsUnconscious,
                HealthRatio: p.Health.Max > 0 ? (float)p.Health.Current / p.Health.Max : 0f,
                WeaponId: null);
            var frame = WorldPerceptionFrame.Create(
                hour: _clock.Hour,
                players: _playerObsBuf,
                day: _clock.Day,
                daylight: _renderFx.Daylight,
                trainsRunning: true,
                story: _storyState);
            TickPolice(in frame, step);
            _npcWorld.TickAll(in frame, step);
            var fired = TakeNpcShots();
            shots += fired.Count;
            world.AbsorbNpcShots(fired);
        }

        foreach (var agent in _npcWorld.Agents)
            if (agent.Brain.NeuralMilitia && !agent.Entity.IsDead)
                _log.Info($"Harness militia unit {agent.Entity.Id} on {agent.Entity.MapId} at {agent.Entity.X:0},{agent.Entity.Y:0}");
        world.RefreshVisibleNpcs();
        var state = _police.GetState(p.PlayerId);
        var nn = _militiaNeural is null ? "no policy" : _militiaNeural.Describe();
        _log.Info($"Harness militia: {seconds:0.#}s, wanted {state.Stars}*, neural units {CountNeuralUnits()}, shots {shots}, {nn}");
    }
}
