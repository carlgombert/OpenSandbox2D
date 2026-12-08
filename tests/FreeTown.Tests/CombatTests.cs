using FreeTown.Combat;
using FreeTown.Entities;
using FreeTown.World;

namespace FreeTown.Tests;

public class CombatTests
{
    [Fact]
    public void Health_Damage_ReachesDead()
    {
        var hp = new Health(3);
        hp.Damage(1);
        Assert.Equal(2, hp.Current);
        Assert.False(hp.IsDead);
        hp.Damage(5);
        Assert.True(hp.IsDead);
        Assert.Equal(0, hp.Current);
    }

    [Fact]
    public void Projectile_Step_MovesByVelocity()
    {
        var p = new Projectile(10, 20, 100, 0, 1, 0);
        p.Step(0.1f);
        Assert.Equal(20f, p.X);
        Assert.Equal(20f, p.Y);
    }

    [Fact]
    public void DeadNpc_IsNotAdjacent()
    {
        var npc = new Npc("x", "X", "X", "m", 5, 5, "d", "pink", maxHealth: 1);
        Assert.True(npc.IsAdjacentTo(5, 5));
        npc.Health.Damage(1);
        Assert.True(npc.IsDead);
        Assert.False(npc.IsAdjacentTo(5, 5));
    }

    [Fact]
    public void ProjectileHit_Aabb_DetectsOverlap()
    {
        var p = new Projectile(14, 14, 0, 0, 1, 0);
        Assert.True(ProjectileHit.HitsAabb(p, 10, 10, 12, 16));
        Assert.False(ProjectileHit.HitsAabb(p, 40, 40, 12, 16));
    }

    [Fact]
    public void WeaponsJson_LoadsPistol()
    {
        var root = FindRepoRoot();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(root, "content", "data", "weapons.json"));
        Assert.True(weapons.ContainsKey("pistol"));
        Assert.True(weapons["pistol"].Damage > 0);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "FreeTown.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("repo root");
    }
}
