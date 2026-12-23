using OpenSandbox2D.Core.Pad;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Scenes;

/// <summary>Read-only views the host needs for gamepad aiming and rumble. No device reads here.</summary>
public sealed partial class WorldScene
{
    /// <summary>The local player's shoulder in world pixels: twin-stick aim is measured from here.</summary>
    public (float X, float Y) PadAimOrigin => _combat.ShoulderOf(_player);

    /// <summary>Gun recoil (|px|) and hurt vignette (0..1) this frame, which the rumble mixer watches.</summary>
    public (float Recoil, float Hurt) CombatFeedback => (MathF.Abs(_combat.Fx.GunRecoil), _combat.Fx.HurtVignette);

    /// <summary>
    /// Hostiles on screen for gamepad aim assist (torso centres): mission enemies, opposing Arena bots,
    /// militia while wanted and NPCs who have chosen to fight. Civilians never pull the aim.
    /// </summary>
    public void CollectAimTargets(List<AimTarget> into, int localArenaTeam, bool wanted)
    {
        into.Clear();
        foreach (var npc in _npcs)
        {
            if (npc.Health.IsDead || npc.OffStage || npc.IsMissionAlly)
                continue;
            bool hostile;
            if (npc.IsArenaBot)
                hostile = localArenaTeam == 0 || npc.ArenaTeam != localArenaTeam;
            else
                hostile = npc.IsMissionEnemy || (npc.IsPolice && wanted) || (npc.Alerted && npc.Panic == PanicKind.Fight);
            if (hostile)
                into.Add(new AimTarget(npc.X + Npc.BodyWidth / 2f, npc.Y + Npc.BodyHeight / 2f));
        }
    }
}
