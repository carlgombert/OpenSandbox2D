namespace FreeTown.Combat;

public sealed class Projectile
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public int Damage { get; }
    public int OwnerPlayerId { get; }
    public bool Alive { get; set; } = true;
    public float Radius { get; } = 2f;

    public Projectile(float x, float y, float vx, float vy, int damage, int ownerPlayerId)
    {
        X = x;
        Y = y;
        Vx = vx;
        Vy = vy;
        Damage = damage;
        OwnerPlayerId = ownerPlayerId;
    }

    public void Step(float dt)
    {
        X += Vx * dt;
        Y += Vy * dt;
    }
}
