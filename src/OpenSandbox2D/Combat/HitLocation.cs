using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Combat;

/// <summary>Resolved impact point in 16×24 character sprite space and its anatomical <see cref="HitZone"/>.</summary>
public readonly record struct BodyHitResult(
    HitZone Zone,
    byte SpriteX,
    byte SpriteY,
    float DrawHitX,
    float DrawHitY);

/// <summary>
/// Maps a swept bullet impact on a 3/4 character hurtbox into exact 16×24 sprite coordinates
/// (matching <c>tools/artgen/characters.py</c>: head rows 0..9, torso 10..15, arms 1..4 &amp; 11..14,
/// legs 16..23) and an anatomical <see cref="HitZone"/>. Pure C#.
/// </summary>
public static class HitLocation
{
    public const int SpriteWidth = 16;
    public const int SpriteHeight = 24;

    /// <summary>
    /// Resolve where a bullet struck a character's 16×24 body.
    /// Horizontal/diagonal shots use the ray chord midpoint through the hurtbox; near-vertical shots
    /// respect the player's crosshair aim point when it sits over the target so headshots and limb
    /// shots work reliably from any cardinal direction.
    /// </summary>
    public static BodyHitResult Resolve(
        float prevX,
        float prevY,
        float dirX,
        float dirY,
        float bulletHeight,
        bool hasAimPoint,
        float aimX,
        float aimY,
        float targetCenterX,
        float targetFootY,
        Box hurtbox,
        Facing facing,
        DismemberedParts alreadySevered)
    {
        var spriteLeft = targetCenterX - SpriteWidth * 0.5f;
        var spriteTop = targetFootY - SpriteHeight;

        // Compute full ray chord across the hurtbox so bullets entering a vertical or horizontal face
        // evaluate where they actually pass through the body rather than always hugging the entry edge.
        RayBoxChord(prevX, prevY, dirX, dirY, hurtbox, out var midX, out var midGroundY);
        var drawX = midX;
        var drawY = midGroundY - bulletHeight;

        // When the player intentionally places their crosshair over this body, honor their vertical aim
        // on steep north/south shots (where a 2D ray would otherwise always clip the bottom/top edge)
        // and honor explicit outer-arm targeting.
        if (hasAimPoint)
        {
            var aimSpriteX = aimX - spriteLeft;
            var aimSpriteY = aimY - spriteTop;
            var aimOnBody = aimSpriteX >= -2f && aimSpriteX <= SpriteWidth + 2f &&
                            aimSpriteY >= -1f && aimSpriteY <= SpriteHeight + 1f;
            if (aimOnBody)
            {
                if (MathF.Abs(dirY) > 0.65f)
                    drawY = aimY;
                else
                    drawY = drawY * 0.55f + aimY * 0.45f;

                if (MathF.Abs(dirX) > 0.65f)
                    drawX = drawX * 0.4f + aimX * 0.6f;
                else
                    drawX = aimX;
            }
        }

        var localX = Math.Clamp(drawX - spriteLeft, 1f, SpriteWidth - 2f);
        var localY = Math.Clamp(drawY - spriteTop, 1f, SpriteHeight - 2f);

        var sx = (byte)Math.Clamp((int)MathF.Round(localX), 1, SpriteWidth - 2);
        var sy = (byte)Math.Clamp((int)MathF.Round(localY), 1, SpriteHeight - 2);

        var zone = Classify(sx, sy, facing, dirX);

        // If that extremity is already gone, redirect the wound onto the adjacent intact body region
        // so hits never land on thin air.
        if (zone != HitZone.Torso && (alreadySevered & BodyDamageState.PartForZone(zone)) != 0)
        {
            zone = HitZone.Torso;
            sx = (byte)Math.Clamp((int)sx, 5, 10);
            sy = (byte)Math.Clamp((int)sy, 10, 15);
        }

        // Convert sprite X into canonical South-facing coordinates for consistent wound storage.
        var southX = CanonicalSouthX(sx, facing, zone);
        return new BodyHitResult(zone, southX, sy, drawX, drawY);
    }

    public static HitZone Classify(int spriteX, int spriteY, Facing facing, float bulletDirX)
    {
        if (spriteY <= 9)
            return HitZone.Head;

        if (spriteY >= 16)
        {
            return facing switch
            {
                Facing.North => spriteX < 8 ? HitZone.LeftLeg : HitZone.RightLeg,
                Facing.East => spriteX >= 8 ? HitZone.RightLeg : HitZone.LeftLeg,
                Facing.West => spriteX < 8 ? HitZone.LeftLeg : HitZone.RightLeg,
                // Facing South: viewer's left (x < 8) is the character's anatomical right leg.
                _ => spriteX < 8 ? HitZone.RightLeg : HitZone.LeftLeg
            };
        }

        // Mid-body (rows 10..15): torso center vs outer arms.
        if (facing is Facing.South or Facing.North)
        {
            if (spriteX <= 4)
                return facing == Facing.North ? HitZone.LeftArm : HitZone.RightArm;
            if (spriteX >= 11)
                return facing == Facing.North ? HitZone.RightArm : HitZone.LeftArm;
            return HitZone.Torso;
        }

        // Side profile (East/West): outer shoulders/forearms sit around x <= 4 or x >= 11,
        // and low-mid grazes on the near side hit the near arm.
        var nearArm = facing == Facing.East ? HitZone.RightArm : HitZone.LeftArm;
        var farArm = facing == Facing.East ? HitZone.LeftArm : HitZone.RightArm;
        if (spriteX <= 4)
            return bulletDirX > 0f ? nearArm : farArm;
        if (spriteX >= 11)
            return bulletDirX < 0f ? nearArm : farArm;
        return HitZone.Torso;
    }

    /// <summary>Map an impact column from the current facing into canonical South-facing sprite X (0..15).</summary>
    private static byte CanonicalSouthX(byte spriteX, Facing facing, HitZone zone)
    {
        var x = facing switch
        {
            Facing.North => 15 - spriteX,
            Facing.East => zone switch
            {
                HitZone.RightArm => 3,
                HitZone.LeftArm => 12,
                HitZone.RightLeg => 6,
                HitZone.LeftLeg => 9,
                _ => Math.Clamp((int)spriteX, 5, 10)
            },
            Facing.West => zone switch
            {
                HitZone.LeftArm => 12,
                HitZone.RightArm => 3,
                HitZone.LeftLeg => 9,
                HitZone.RightLeg => 6,
                _ => Math.Clamp((int)spriteX, 5, 10)
            },
            _ => spriteX
        };
        return (byte)Math.Clamp(x, 1, SpriteWidth - 2);
    }

    private static void RayBoxChord(
        float ox,
        float oy,
        float dx,
        float dy,
        Box box,
        out float midX,
        out float midY)
    {
        var tMin = float.NegativeInfinity;
        var tMax = float.PositiveInfinity;

        if (MathF.Abs(dx) > 1e-5f)
        {
            var tx0 = (box.X - ox) / dx;
            var tx1 = (box.X + box.W - ox) / dx;
            tMin = MathF.Max(tMin, MathF.Min(tx0, tx1));
            tMax = MathF.Min(tMax, MathF.Max(tx0, tx1));
        }

        if (MathF.Abs(dy) > 1e-5f)
        {
            var ty0 = (box.Y - oy) / dy;
            var ty1 = (box.Y + box.H - oy) / dy;
            tMin = MathF.Max(tMin, MathF.Min(ty0, ty1));
            tMax = MathF.Min(tMax, MathF.Max(ty0, ty1));
        }

        if (float.IsInfinity(tMin) || float.IsInfinity(tMax) || tMin > tMax)
        {
            midX = box.CenterX;
            midY = box.CenterY;
            return;
        }

        var tMid = (MathF.Max(0f, tMin) + MathF.Max(0f, tMax)) * 0.5f;
        midX = ox + dx * tMid;
        midY = oy + dy * tMid;
    }
}
