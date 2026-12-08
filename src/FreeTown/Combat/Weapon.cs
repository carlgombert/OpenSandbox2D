namespace FreeTown.Combat;

public sealed class Weapon
{
    public string Id { get; }
    public int Damage { get; }
    public float FireInterval { get; }
    public float ProjectileSpeed { get; }
    public float Spread { get; }
    public int PelletCount { get; }

    public Weapon(
        string id,
        int damage,
        float fireInterval,
        float projectileSpeed,
        float spread = 0f,
        int pelletCount = 1)
    {
        Id = id;
        Damage = damage;
        FireInterval = fireInterval;
        ProjectileSpeed = projectileSpeed;
        Spread = spread;
        PelletCount = Math.Max(1, pelletCount);
    }
}
