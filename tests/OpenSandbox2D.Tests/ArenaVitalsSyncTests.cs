using OpenSandbox2D.Arena;
using Xunit;

namespace OpenSandbox2D.Tests;

public sealed class ArenaVitalsSyncTests
{
    private static ArenaCombatant Fighter(int armor = 0)
    {
        var c = new ArenaCombatant("b:bot1", -1, "bot1", "Bot", ArenaTeam.Bravo, new LoadoutDef("slot_1", "Test", "rifle", "pistol", ArenaPerks.Lightweight));
        c.PrepareForSpawn(100);
        c.ArmorHp = armor;
        c.SyncedArmor = armor;
        return c;
    }

    /// <summary>One frame of the arena loop: pull, (match step), push regen back onto the world body.</summary>
    private static (int Health, int Armor) Frame(ArenaCombatant c, int worldHealth, int worldArmor, int regen = 0)
    {
        ArenaVitalsSync.PullDamage(c, worldHealth, worldArmor);
        c.Health = Math.Min(c.MaxHealth, c.Health + regen);
        worldHealth += ArenaVitalsSync.RegenOwed(c, worldHealth);
        worldArmor = c.ArmorHp;
        ArenaVitalsSync.MarkSynced(c, worldHealth, worldArmor);
        return (worldHealth, worldArmor);
    }

    [Fact]
    public void WorldDamage_IsNotHealedBackNextFrame()
    {
        var c = Fighter();
        var (hp, _) = Frame(c, worldHealth: 65, worldArmor: 0); // a 35-damage rifle hit landed

        Assert.Equal(65, hp);
        Assert.Equal(65, c.Health);
    }

    [Fact]
    public void Damage_AccumulatesAcrossFrames_UntilDead()
    {
        var c = Fighter();
        int hp = 100;
        for (int i = 0; i < 4; i++)
            (hp, _) = Frame(c, Math.Max(0, hp - 30), 0);

        Assert.Equal(0, hp);
        Assert.Equal(0, c.Health);
    }

    [Fact]
    public void MatchRegen_FlowsBackToWorld()
    {
        var c = Fighter();
        var (hp, _) = Frame(c, 60, 0);
        (hp, _) = Frame(c, hp, 0, regen: 12);

        Assert.Equal(72, hp);
        Assert.Equal(72, c.Health);
    }

    [Fact]
    public void ArmorLoss_IsKept()
    {
        var c = Fighter(armor: 50);
        var (_, armor) = Frame(c, 100, worldArmor: 20);

        Assert.Equal(20, armor);
        Assert.Equal(20, c.ArmorHp);
    }

    [Fact]
    public void StreakArmor_GrantedBetweenFrames_SurvivesThePull()
    {
        var c = Fighter(armor: 20);
        c.ArmorHp = 100; // Heavy Flak Vest activates outside the match step

        var (_, armor) = Frame(c, 100, worldArmor: 20);

        Assert.Equal(100, armor);
        Assert.Equal(100, c.ArmorHp);
    }

    [Fact]
    public void LocalPlayerArmor_IsLeftAlone()
    {
        var c = Fighter(armor: 40);
        c.ArmorHp = 25; // absorbed directly on the combatant by CombatSystem

        ArenaVitalsSync.PullDamage(c, 100, worldArmor: null);

        Assert.Equal(25, c.ArmorHp);
    }
}
