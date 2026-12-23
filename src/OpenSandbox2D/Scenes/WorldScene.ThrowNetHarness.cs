using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Net;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Throwing;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Screenshot harness for LAN throwing without a second machine (<c>--throw lan_carry | lan_hit</c>): a stand-in
/// remote player (guest 1) stands east of the player, and the scene is fed the messages that guest would send.
/// <c>lan_carry</c>: the guest lifts a chair, which rides over their head. <c>lan_hit</c>: the guest throws it at the
/// player; the copy strikes the local player and leaves NPCs to the host's rules.
/// </summary>
public sealed partial class WorldScene
{
    private bool DebugStageThrowLan(string kind, float px, float py)
    {
        var def = _throwables.ById("chair") ?? _throwables.All.FirstOrDefault();
        if (def is null)
            return false;

        var (gx, gy) = ResolveWalkableGroundPoint(px + 56f, py);
        var guest = new RemotePlayer(1, new NetLook("crop", "black", "jacket", "fair"));
        guest.Apply(new PlayerStateMessage(1, _map.Id, gx - Player.BodyWidth * 0.5f, gy - Player.BodyHeight,
            (byte)Facing.West, 0, false, false, "", 0f, 0f, 100, ""));
        NetActive = true;
        NetId = NetProtocol.HostNetId;
        RemotePlayers = new[] { guest };

        const string objectId = "1:1";
        ApplyNetThrowHold(new ThrowHoldMessage(1, _map.Id, objectId, "obj:" + objectId, (byte)ThrowSource.Prop,
            def.Props.FirstOrDefault() ?? "chair", def.Id, "", 1, gx, gy));
        const float dt = 1f / 60f;
        UpdateThrowing(PlayerIntent.None(_player.PlayerId), dt);
        CenterCamera(px + 28f, py);
        if (kind == "lan_carry")
            return true;

        // The guest throws it at the player: same launch the guest's machine would compute.
        var tuning = _throwables.Tuning;
        var launch = ThrowPhysics.Aim(gx, gy, tuning.HoldHeight, px, py, def.Weight, tuning, -1f, 0f);
        ApplyNetThrowLaunch(new ThrowLaunchMessage(1, _map.Id, objectId, gx, gy, tuning.HoldHeight,
            launch.Vx, launch.Vy, launch.Vz, -6f));
        var before = _player.Health.Current;
        for (var i = 0; i < 90 && _player.Health.Current == before; i++)
        {
            UpdateThrowing(PlayerIntent.None(_player.PlayerId), dt);
            StepCombat(PlayerIntent.None(_player.PlayerId), dt, Facing.East);
        }
        for (var k = 0; k < 4; k++)
            UpdateThrowing(PlayerIntent.None(_player.PlayerId), dt);
        Console.WriteLine($"Harness throw lan_hit: player health {before} -> {_player.Health.Current}, " +
                         $"outbox {NetOutbox.Count} message(s) (a copy announces nothing)");
        return true;
    }
}
