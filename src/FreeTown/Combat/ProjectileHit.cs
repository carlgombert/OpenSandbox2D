using FreeTown.World;

namespace FreeTown.Combat;

public static class ProjectileHit
{
    public static bool HitsTileSolid(TileMap map, Projectile p)
    {
        var tx = (int)MathF.Floor(p.X / map.TileSize);
        var ty = (int)MathF.Floor(p.Y / map.TileSize);
        return map.IsBlocked(tx, ty);
    }

    public static bool HitsAabb(Projectile p, float x, float y, float w, float h)
    {
        var closestX = Math.Clamp(p.X, x, x + w);
        var closestY = Math.Clamp(p.Y, y, y + h);
        var dx = p.X - closestX;
        var dy = p.Y - closestY;
        return dx * dx + dy * dy <= p.Radius * p.Radius;
    }
}
