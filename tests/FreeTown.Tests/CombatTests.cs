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
    public void Health_ReviveFull_AfterDeath()
    {
        var hp = new Health(5);
        hp.Damage(5);
        Assert.True(hp.IsDead);
        hp.ReviveFull();
        Assert.False(hp.IsDead);
        Assert.Equal(5, hp.Current);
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
        var npc = new Npc("x", "X", "X", "m", 5, 5, 16, "d", "pink", maxHealth: 1);
        Assert.True(npc.IsAdjacentTo(5, 5, 16));
        npc.Health.Damage(1);
        Assert.True(npc.IsDead);
        Assert.False(npc.IsAdjacentTo(5, 5, 16));
    }

    [Fact]
    public void ProjectileHit_Aabb_DetectsOverlap()
    {
        var p = new Projectile(14, 14, 0, 0, 1, 0);
        Assert.True(ProjectileHit.HitsAabb(p, 10, 10, 12, 16));
        Assert.False(ProjectileHit.HitsAabb(p, 40, 40, 12, 16));
    }

    [Fact]
    public void WeaponsJson_LoadsThreeGuns_WithShotgunPellets()
    {
        var root = FindRepoRoot();
        var weapons = WeaponCatalog.LoadFromFile(Path.Combine(root, "content", "data", "weapons.json"));
        Assert.True(weapons.ContainsKey("pistol"));
        Assert.True(weapons.ContainsKey("shotgun"));
        Assert.True(weapons.ContainsKey("rifle"));
        Assert.True(weapons["shotgun"].PelletCount > 1);
    }

    [Fact]
    public void NpcPanic_Flee_MovesAwayFromThreat()
    {
        var tiles = new int[5 * 5];
        var collision = new bool[5 * 5];
        Array.Fill(tiles, 1);
        var map = new TileMap("t", 5, 5, 16, tiles, collision, 2, 2);
        var npc = new Npc("f", "F", "F", "t", 2, 2, 16, "", "fog", PanicKind.Flee);
        npc.Alerted = true;
        var beforeX = npc.X;
        var beforeY = npc.Y;
        var threatX = npc.X - 8f;
        var threatY = npc.Y;
        NpcPanic.UpdateFlee(npc, threatX, threatY, map, 0.2f);
        Assert.True(NpcPanic.MovedAwayFromThreat(beforeX, beforeY, npc.X, npc.Y, threatX, threatY));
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
