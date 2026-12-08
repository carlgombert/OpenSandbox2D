namespace FreeTown.Combat;

public sealed class Weapon
{
    public string Id { get; }
    public int Damage { get; }
    public float FireInterval { get; }
    public float ProjectileSpeed { get; }
    public float Spread { get; }

    public Weapon(string id, int damage, float fireInterval, float projectileSpeed, float spread = 0f)
    {
        Id = id;
        Damage = damage;
        FireInterval = fireInterval;
        ProjectileSpeed = projectileSpeed;
        Spread = spread;
    }
}
