using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;

namespace OpenSandbox2D.Rendering.Fx;

/// <summary>A body the gore code can draw: an NPC or a player. Positions are the feet, in world pixels.</summary>
public readonly record struct BodyRef(string Id, string SpriteId, float FootX, float FootY, BodyDamageState Damage)
{
    public static BodyRef Of(Npc npc) =>
        new(npc.Id, npc.SpriteId, npc.X + Npc.BodyWidth / 2f, npc.Y + Npc.BodyHeight, npc.BodyDamage);

    public static BodyRef Of(Player player, string spriteId) =>
        new(CombatFx.PlayerBodyId, spriteId, player.X + Player.BodyWidth / 2f, player.Y + Player.BodyHeight, player.BodyDamage);
}
