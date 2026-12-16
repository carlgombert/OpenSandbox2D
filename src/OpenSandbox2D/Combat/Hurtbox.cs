using OpenSandbox2D.Entities;

namespace OpenSandbox2D.Combat;

/// <summary>
/// "Hit what you see": the visible body rectangle shifted down by bullet height, so a bullet
/// drawn over a sprite's torso is a bullet whose ground point is inside the box. Pure.
/// </summary>
public readonly record struct Box(float X, float Y, float W, float H)
{
    public float CenterX => X + W / 2f;
    public float CenterY => Y + H / 2f;
}

public static class Hurtbox
{
    public static Box ForNpc(Npc npc, float bulletHeight) =>
        Body(npc.X + Npc.BodyWidth / 2f, npc.Y + Npc.BodyHeight, 12f, 22f, bulletHeight);

    /// <summary>The player's box is a little narrower: dodging should feel fair.</summary>
    public static Box ForPlayer(Player player, float bulletHeight) =>
        ForPlayerFoot(player.X + Player.BodyWidth / 2f, player.Y + Player.BodyHeight, bulletHeight);

    /// <summary>A player's box from their foot point (remote avatars on LAN have no <see cref="Player"/>).</summary>
    public static Box ForPlayerFoot(float footX, float footY, float bulletHeight) =>
        Body(footX, footY, 8f, 18f, bulletHeight);

    private static Box Body(float centerX, float footY, float width, float height, float bulletHeight) =>
        new(centerX - width / 2f, footY - height - 1f + bulletHeight, width, height);
}
