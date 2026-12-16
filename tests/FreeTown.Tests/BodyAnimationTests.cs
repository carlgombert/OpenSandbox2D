using FreeTown.Combat;
using FreeTown.Core;
using FreeTown.Economy;
using FreeTown.Entities;
using FreeTown.Rendering;
using FreeTown.World;

namespace FreeTown.Tests;

/// <summary>Body animation, gait from lost limbs, and the player taking the same damage and gore as NPCs.</summary>
public class BodyAnimationTests
{
    private const float Dt = 1f / 60f;

    // ---- BodyAnimator ------------------------------------------------------------------------

    /// <summary>Moves an animator along x at <paramref name="speed"/> px/s for <paramref name="seconds"/>.</summary>
    private static float Drive(BodyAnimator a, float x, float speed, float seconds, Facing facing = Facing.East,
        Gait gait = Gait.Normal, bool aiming = false, bool? running = null)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            x += speed * Dt;
            a.Tick(Dt, new BodyAnimInput(x, 0f, facing, speed != 0f, running, gait, aiming));
        }

        return x;
    }

    [Fact]
    public void Npc_SpeedPicksWalkOrRunColumns()
    {
        var walk = new BodyAnimator();
        Drive(walk, 0f, 30f, 1f);
        Assert.False(walk.Running);
        Assert.InRange(walk.Column, BodyFrames.Walk, BodyFrames.Walk + 3);

        var run = new BodyAnimator();
        Drive(run, 0f, 80f, 1f);
        Assert.True(run.Running);
        Assert.InRange(run.Column, BodyFrames.Run, BodyFrames.Run + 3);
    }

    [Fact]
    public void Run_AirborneStridesLiftTheBody()
    {
        var a = new BodyAnimator();
        var x = 0f;
        var lifted = false;
        for (var i = 0; i < 60; i++)
        {
            x += 80f * Dt;
            a.Tick(Dt, new BodyAnimInput(x, 0f, Facing.East, true, Running: true));
            if (a.Column is BodyFrames.Run or BodyFrames.Run + 2)
            {
                Assert.Equal(1, a.Lift);
                lifted = true;
            }
        }

        Assert.True(lifted);
    }

    [Fact]
    public void Stopping_PlantsThenBreathesWhenIdle()
    {
        var a = new BodyAnimator();
        var x = Drive(a, 0f, 30f, 0.5f);
        a.Tick(Dt, new BodyAnimInput(x, 0f, Facing.East, false));
        Assert.Equal(BodyFrames.Plant, a.Column);

        var sawBreath = false;
        for (var i = 0; i < 240; i++)
        {
            a.Tick(Dt, new BodyAnimInput(x, 0f, Facing.East, false));
            sawBreath |= a.Column == BodyFrames.Breathe;
        }

        Assert.True(sawBreath);
    }

    [Fact]
    public void Flinch_AndReach_ShowTheirPoses()
    {
        var a = new BodyAnimator();
        a.Tick(Dt, new BodyAnimInput(0f, 0f, Facing.South, false));
        a.Flinch();
        a.Tick(Dt, new BodyAnimInput(0f, 0f, Facing.South, false));
        Assert.Equal(BodyFrames.Flinch, a.Column);

        Drive(a, 0f, 0f, BodyAnimator.FlinchTime + 0.05f, Facing.South);
        a.Reach();
        a.Tick(Dt, new BodyAnimInput(0f, 0f, Facing.South, false));
        Assert.Equal(BodyFrames.Reach, a.Column);
    }

    [Fact]
    public void TurningAround_PassesThroughASideView()
    {
        var a = new BodyAnimator();
        a.Tick(Dt, new BodyAnimInput(0f, 0f, Facing.South, false));
        a.Tick(Dt, new BodyAnimInput(0f, 0f, Facing.North, false));
        Assert.True(a.Facing is Facing.East or Facing.West);

        Drive(a, 0f, 0f, BodyAnimator.TurnTime + 0.02f, Facing.North);
        Assert.Equal(Facing.North, a.Facing);
    }

    [Fact]
    public void AimingAgainstTheWalk_PlaysTheCycleBackwards()
    {
        var a = new BodyAnimator();
        var x = 0f;
        var phases = new List<int>();
        for (var i = 0; i < 60; i++)
        {
            x -= 30f * Dt; // walking west while aiming east
            a.Tick(Dt, new BodyAnimInput(x, 0f, Facing.East, true, Running: false, Aiming: true));
            if (phases.Count == 0 || phases[^1] != a.Phase)
                phases.Add(a.Phase);
        }

        Assert.Contains(3, phases);
        var i3 = phases.IndexOf(3);
        Assert.True(i3 + 1 < phases.Count);
        Assert.Equal(2, phases[i3 + 1]);
    }

    [Fact]
    public void Hop_AlternatesCrouchAndAirborne()
    {
        var a = new BodyAnimator();
        var x = 0f;
        var sawAir = false;
        var sawCrouch = false;
        for (var i = 0; i < 60; i++)
        {
            x += 20f * Dt;
            a.Tick(Dt, new BodyAnimInput(x, 0f, Facing.East, true, Gait: Gait.Hop));
            sawAir |= a.Lift == 2;
            sawCrouch |= a.Column == BodyFrames.Breathe && a.Lift == 0;
            Assert.False(a.Running);
        }

        Assert.True(sawAir);
        Assert.True(sawCrouch);
    }

    [Fact]
    public void Crawl_UsesTheCrawlColumns()
    {
        var a = new BodyAnimator();
        var x = 0f;
        var cols = new HashSet<int>();
        for (var i = 0; i < 90; i++)
        {
            x += 10f * Dt;
            a.Tick(Dt, new BodyAnimInput(x, 0f, Facing.East, true, Gait: Gait.Crawl));
            cols.Add(a.Column);
        }

        Assert.Equal(new HashSet<int> { BodyFrames.Crawl, BodyFrames.Crawl + 1 }, cols);
    }

    [Fact]
    public void GetUp_KneelsThenStands()
    {
        var a = new BodyAnimator();
        a.GetUp();
        a.Tick(Dt, new BodyAnimInput(0f, 0f, Facing.South, false));
        Assert.True(a.IsGettingUp);
        Assert.Equal(BodyFrames.Kneel, a.Column);

        Drive(a, 0f, 0f, BodyAnimator.GetUpTime + 0.05f, Facing.South);
        Assert.False(a.IsGettingUp);
        Assert.NotEqual(BodyFrames.Kneel, a.Column);
    }

    [Fact]
    public void Teleport_IsNotMeasuredAsSpeed()
    {
        var a = new BodyAnimator();
        a.Tick(Dt, new BodyAnimInput(0f, 0f, Facing.South, false));
        a.Tick(Dt, new BodyAnimInput(400f, 0f, Facing.South, false));
        Assert.True(a.Speed < 0.001f);
    }

    [Fact]
    public void BodyFrames_PackRoundTripsAndOldSheetsFallBack()
    {
        Assert.Equal((BodyFrames.Run + 2, 1), BodyFrames.Unpack(BodyFrames.Pack(BodyFrames.Run + 2, 1)));
        Assert.Equal((BodyFrames.Crawl + 1, 2), BodyFrames.Unpack(BodyFrames.Pack(BodyFrames.Crawl + 1, 2)));

        Assert.Equal(BodyFrames.Run + 1, BodyFrames.Resolve(BodyFrames.Run + 1, BodyFrames.Count));
        Assert.Equal(1, BodyFrames.Resolve(BodyFrames.Run + 1, 4)); // run falls back to the walk step
        Assert.Equal(0, BodyFrames.Resolve(BodyFrames.Sit, 4));
    }

    [Fact]
    public void Diagonals_FaceUpOrDown()
    {
        Assert.Equal(Facing.South, WalkAnim.FromIntent(1, 1, Facing.East));
        Assert.Equal(Facing.South, WalkAnim.FromIntent(-1, 1, Facing.East));
        Assert.Equal(Facing.North, WalkAnim.FromIntent(1, -1, Facing.West));
        Assert.Equal(Facing.North, WalkAnim.FromIntent(-1, -1, Facing.West));
        Assert.Equal(Facing.East, WalkAnim.FromIntent(1, 0, Facing.South));
    }

    // ---- Player movement ---------------------------------------------------------------------

    private static TileMap Open(int w = 30, int h = 30)
    {
        var tiles = new int[w * h];
        Array.Fill(tiles, 1);
        return new TileMap("open", w, h, 16, tiles, new bool[w * h], 1, 1);
    }

    private static (float Dx, float Dy) Walk(Player p, TileMap map, int mx, int my, float seconds, bool sprint = false)
    {
        var x0 = p.X;
        var y0 = p.Y;
        for (var t = 0f; t < seconds; t += Dt)
        {
            p.Update(map, new PlayerIntent(0, mx, my, false, sprint: sprint), Dt);
            p.Anim.Tick(Dt, p.AnimInput);
        }

        return (p.X - x0, p.Y - y0);
    }

    [Fact]
    public void Player_DiagonalIsNoFasterThanStraight()
    {
        var map = Open();
        var p = new Player(0, 200f, 200f);
        Walk(p, map, 1, 1, 0.3f);
        var (dx, dy) = Walk(p, map, 1, 1, 0.5f);
        Assert.InRange(MathF.Sqrt(dx * dx + dy * dy), Player.Speed * 0.5f - 1.5f, Player.Speed * 0.5f + 1.5f);
        Assert.Equal(Facing.South, p.Facing);
    }

    [Fact]
    public void Player_RampsUpFromAStandstill()
    {
        var map = Open();
        var p = new Player(0, 200f, 200f);
        p.Update(map, new PlayerIntent(0, 1, 0, false), Dt);
        Assert.True(p.X - 200f < Player.Speed * Dt * 0.6f);
    }

    [Fact]
    public void Player_OneLegHopsSlowlyAndCannotSprint()
    {
        var map = Open();
        var p = new Player(0, 200f, 200f);
        p.BodyDamage.Sever(DismemberedParts.LeftLeg);
        Assert.Equal(Gait.Hop, p.BodyDamage.Gait);
        Walk(p, map, 1, 0, 0.3f, sprint: true);
        var (dx, _) = Walk(p, map, 1, 0, 0.5f, sprint: true);
        Assert.False(p.IsSprinting);
        Assert.InRange(dx, Player.Speed * 0.42f * 0.5f - 1.5f, Player.Speed * 0.42f * 0.5f + 1.5f);
    }

    [Fact]
    public void Player_NoLegsCrawls()
    {
        var p = new Player(0, 200f, 200f);
        p.BodyDamage.SeverMask(DismemberedParts.LeftLeg | DismemberedParts.RightLeg);
        Assert.Equal(Gait.Crawl, p.BodyDamage.Gait);
        Assert.Equal(0.18f, p.BodyDamage.MoveSpeedScale);
        Assert.False(p.BodyDamage.CanSprint);
    }

    [Fact]
    public void Player_StaysPutWhileGettingUp()
    {
        var map = Open();
        var p = new Player(0, 200f, 200f);
        p.Anim.GetUp();
        var (dx, dy) = Walk(p, map, 1, 0, 0.2f);
        Assert.Equal(0f, dx);
        Assert.Equal(0f, dy);
    }

    // ---- Limbs ---------------------------------------------------------------------------------

    [Fact]
    public void Arms_OneArmSwaysLongGunsBothArmsDisarm()
    {
        var body = new BodyDamageState();
        Assert.Equal(1f, body.HandlingSpreadScale(twoHanded: true));

        body.Sever(DismemberedParts.LeftArm);
        Assert.True(body.IsOneArmed);
        Assert.False(body.IsDisarmed);
        Assert.True(body.HandlingSpreadScale(twoHanded: true) > body.HandlingSpreadScale(twoHanded: false));
        Assert.True(body.HandlingSpreadScale(twoHanded: false) > 1f);

        body.Sever(DismemberedParts.RightArm);
        Assert.True(body.IsDisarmed);
        Assert.False(body.IsOneArmed);
    }

    [Fact]
    public void Limbs_SetFromSaveAndRestoredByDressing()
    {
        var body = new BodyDamageState();
        body.SetSeveredLimbs(DismemberedParts.RightLeg | DismemberedParts.LeftArm | DismemberedParts.Head);
        Assert.Equal(DismemberedParts.RightLeg | DismemberedParts.LeftArm, body.SeveredLimbs); // the head is not a limb
        Assert.Equal(Gait.Hop, body.Gait);

        Assert.True(body.RestoreLimbs());
        Assert.Equal(DismemberedParts.None, body.SeveredLimbs);
        Assert.Equal(Gait.Normal, body.Gait);
    }

    [Fact]
    public void FieldDressing_RestoresLimbsEvenAtFullHealth()
    {
        var items = new ItemCatalog(new[]
        {
            new ItemDef("field_dressing", "", "Field dressing", ItemCategory.Consumable, heal: 65, stopsBleed: true,
                restoresLimbs: true)
        });
        var inv = new Inventory(id => items.GetOrFallback(id).MaxStack);
        inv.Give("field_dressing", 1);
        var p = new Player(0, 0f, 0f);
        p.BodyDamage.Sever(DismemberedParts.LeftLeg);

        Assert.Equal(ItemUseResult.Healed, ItemUse.TryUseSelected(inv, items, p.Health, out _, p.BodyDamage));
        Assert.Equal(DismemberedParts.None, p.BodyDamage.SeveredLimbs);
        Assert.Equal(0, inv.GetCount("field_dressing"));
    }

    [Fact]
    public void FieldDressingInItemsJson_RestoresLimbs()
    {
        var items = ItemCatalog.LoadFromFile(Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content", "data", "items.json"));
        Assert.True(items.TryGet("field_dressing", out var dressing));
        Assert.True(dressing!.RestoresLimbs);
    }

    [Fact]
    public void Revive_ResetsLimbsOnlyAfterDeath()
    {
        var p = new Player(0, 0f, 0f);
        p.BodyDamage.Sever(DismemberedParts.LeftLeg);
        p.Health.Damage(10);
        p.Health.ReviveFull(); // a nap or a heal, not a death
        Assert.Equal(DismemberedParts.LeftLeg, p.BodyDamage.SeveredLimbs);

        p.Health.Damage(p.Health.Max);
        p.Health.ReviveFull();
        Assert.Equal(DismemberedParts.None, p.BodyDamage.SeveredLimbs);
        Assert.True(p.Anim.IsGettingUp);
    }

    // ---- The player takes the gore an NPC takes ------------------------------------------------

    private static IReadOnlyDictionary<string, Weapon> Weapons() =>
        WeaponCatalog.LoadFromFile(Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content", "data", "weapons.json"));

    [Fact]
    public void BoltSniperHeadshot_PopsThePlayersHead()
    {
        var w = Weapons()["bolt_sniper"];
        var r = DamageModel.Evaluate(w.Damage, HitZone.Head, 40f, w, 100, 100, 0f, new BodyDamageState(),
            isPlayerTarget: true, canKill: true, postMortem: false, new Random(1));
        Assert.Equal(DismemberedParts.Head, r.NewlySevered);
        Assert.True(r.HeadPopped);
    }

    [Fact]
    public void HeavyRoundToALimb_BurstsIt_PistolDoesNot()
    {
        var weapons = Weapons();
        var sniper = weapons["bolt_sniper"];
        var heavy = DamageModel.Evaluate(sniper.Damage, HitZone.LeftLeg, 40f, sniper, 100, 100, 0f, new BodyDamageState(),
            isPlayerTarget: true, canKill: true, postMortem: false, new Random(1));
        Assert.Equal(DismemberedParts.LeftLeg, heavy.NewlySevered);
        Assert.True(heavy.LimbBurst);

        var pistol = weapons["pistol"];
        var light = DamageModel.Evaluate(pistol.Damage, HitZone.LeftLeg, 40f, pistol, 100, 100, 0f, new BodyDamageState(),
            isPlayerTarget: true, canKill: true, postMortem: false, new Random(1));
        Assert.False(light.LimbBurst);
    }

    [Fact]
    public void Rocket_TearsThePlayerApartLikeAnNpc()
    {
        var map = Open();
        var player = new Player(0, 200f, 200f);
        var sys = new CombatSystem(new CombatConfig(), Weapons(), map.IsBlocked, seed: 3);
        sys.ResolveExplosion(
            ex: player.X + Player.BodyWidth * 0.5f,
            ey: player.Y + Player.BodyHeight,
            radius: 56f,
            blastDamage: 145,
            selfDamageScale: 0.65f,
            weaponId: "rpg",
            ownerPlayerId: -1,
            isRemote: false,
            fromAlly: false,
            map: map,
            npcs: Array.Empty<Npc>(),
            player: player,
            directPlayer: true,
            ownerNpcId: "shooter");

        Assert.True(player.Health.IsDead);
        Assert.True(player.BodyDamage.IsObliterated);
        Assert.Equal(DismemberedParts.LeftArm | DismemberedParts.RightArm | DismemberedParts.LeftLeg | DismemberedParts.RightLeg,
            player.BodyDamage.SeveredLimbs);
        Assert.Contains(sys.Events, e =>
            e.Kind == CombatEventKind.PlayerKilled && e.Player == player && (e.Severed & DismemberedParts.Obliterated) != 0);
    }

    [Fact]
    public void PointBlankShotgun_LandsMoreThanOnePelletOnThePlayer()
    {
        var map = Open();
        var player = new Player(0, 200f, 200f);
        var shooter = new Npc("gun", "", "Gun", "open", 0, 0, 16, "", "fog") { };
        shooter.X = player.X - 14f;
        shooter.Y = player.Y;
        var sys = new CombatSystem(new CombatConfig(), Weapons(), map.IsBlocked, seed: 5);
        sys.FireNpc(shooter, player.X + Player.BodyWidth / 2f, player.Y + Player.BodyHeight, map, "shotgun");
        var hits = 0;
        for (var i = 0; i < 6; i++)
        {
            sys.ClearEvents();
            sys.Step(Dt, map, new[] { shooter }, player);
            hits += sys.Events.Count(e => e.Kind is CombatEventKind.PlayerHit or CombatEventKind.PlayerKilled);
        }

        Assert.True(hits >= 3, $"only {hits} pellets landed");
    }

    [Fact]
    public void SurvivedBlast_LeavesBleedingAndShrapnel()
    {
        var map = Open();
        var player = new Player(0, 200f, 200f);
        var sys = new CombatSystem(new CombatConfig(), Weapons(), map.IsBlocked, seed: 3);
        sys.ResolveExplosion(
            ex: player.X + Player.BodyWidth * 0.5f + 16f,
            ey: player.Y + Player.BodyHeight,
            radius: 56f,
            blastDamage: 30,
            selfDamageScale: 0.65f,
            weaponId: "rpg",
            ownerPlayerId: -1,
            isRemote: false,
            fromAlly: false,
            map: map,
            npcs: Array.Empty<Npc>(),
            player: player,
            ownerNpcId: "shooter");

        Assert.False(player.Health.IsDead);
        Assert.True(player.BodyDamage.IsBleeding);
        Assert.True(player.BodyDamage.Wounds.Count >= 3);
    }
}
