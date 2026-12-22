using OpenSandbox2D.Audio;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Throwing;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Tests;

public class ThrowingTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpenSandbox2D.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("OpenSandbox2D.sln");
    }

    [Fact]
    public void ThrowablesJson_ParsesAndReferencesValidSfxPaletteAndItems()
    {
        var root = RepoRoot();
        var dataDir = Path.Combine(root, "content", "data");
        Palette.Load(Path.Combine(dataDir, "palette.json"));
        var items = ItemCatalog.LoadFromFile(Path.Combine(dataDir, "items.json"));
        var sfx = SfxRecipe.LoadFromFile(Path.Combine(dataDir, "sfx.json"));
        var catalog = ThrowableCatalog.LoadFromFile(Path.Combine(dataDir, "throwables.json"));

        Assert.NotEmpty(catalog.All);
        Assert.NotNull(catalog.Critter);
        Assert.NotNull(catalog.Body);
        Assert.NotNull(catalog.ItemFallback);
        Assert.Equal("chair", catalog.ForProp("chair")?.Id);
        Assert.Equal("crate", catalog.ForProp("crate")?.Id);
        Assert.Equal("pot", catalog.ForProp("plant_pot")?.Id);
        Assert.Equal("bottle", catalog.ForItem("kvass")?.Id);
        Assert.Equal("loose_item", catalog.ForItem("bread")?.Id);
        Assert.Null(catalog.ForProp("nonexistent_building_wall"));

        var checkedSfx = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in catalog.All)
        {
            Assert.True(def.Weight > 0f, def.Id);
            foreach (var color in def.Debris)
                Assert.True(Palette.TryNamed(color, out _), $"{def.Id}: unknown palette color '{color}'");
            foreach (var drop in def.Drops)
                Assert.True(items.TryGet(drop.ItemId, out _), $"{def.Id}: unknown drop item '{drop.ItemId}'");
            foreach (var sfxId in def.SfxIds)
            {
                if (!checkedSfx.Add(sfxId))
                    continue;
                Assert.True(sfx.TryGetValue(sfxId, out var recipe), $"{def.Id}: missing SFX '{sfxId}' in sfx.json");
                var pcm = SfxSynth.Render(recipe!);
                Assert.True(pcm.Length > SfxSynth.SampleRate * 0.04, sfxId);
                Assert.True(Math.Abs((int)pcm[^1]) < 200, $"{sfxId} ends with a click");
            }
        }
    }

    [Fact]
    public void ThrowPhysics_HeavierObjectThrowsShorterAndSlower()
    {
        var t = new ThrowTuning();
        var lightRange = ThrowPhysics.MaxRange(0.8f, t);
        var heavyRange = ThrowPhysics.MaxRange(55f, t);
        Assert.True(lightRange > heavyRange * 2f);
        Assert.True(heavyRange >= t.MinRange);

        var lightSpeed = ThrowPhysics.Speed(0.8f, t);
        var heavySpeed = ThrowPhysics.Speed(55f, t);
        Assert.True(lightSpeed > heavySpeed);
        Assert.True(heavySpeed >= t.MinSpeed);
    }

    [Fact]
    public void ThrowPhysics_AimHitsTargetAlongParabolicArc()
    {
        var t = new ThrowTuning();
        var launch = ThrowPhysics.Aim(100f, 100f, t.HoldHeight, 180f, 100f, 5f, t);
        Assert.Equal(180f, launch.LandX, 0.05f);
        Assert.Equal(100f, launch.LandY, 0.05f);

        var (_, _, midZ) = ThrowPhysics.PointAt(100f, 100f, t.HoldHeight, launch, launch.FlightTime * 0.5f, t);
        var (endX, endY, endZ) = ThrowPhysics.PointAt(100f, 100f, t.HoldHeight, launch, launch.FlightTime, t);
        Assert.True(midZ > t.HoldHeight * 0.5f);
        Assert.Equal(180f, endX, 0.2f);
        Assert.Equal(100f, endY, 0.2f);
        Assert.Equal(0f, endZ, 0.2f);
    }

    [Fact]
    public void ThrowPhysics_BreakableBottleShattersOnTargetHit_AndSkipsThrower()
    {
        var t = new ThrowTuning();
        var bottle = new ThrowableDef
        {
            Id = "bottle",
            Weight = 0.8f,
            Damage = 14,
            Knockback = 75f,
            Breaks = true,
            BreakSpeed = 90f
        };
        var o = new ThrownObject(1, bottle, ThrowSource.Item, "kvass") { X = 100f, Y = 100f, Z = t.HoldHeight };
        o.Hold(playerId: 0, npcId: null);
        var launch = ThrowPhysics.Aim(100f, 100f, t.HoldHeight, 160f, 100f, bottle.Weight, t);
        o.Release(launch, spin: 10f);

        var targets = new[]
        {
            new ThrowTarget("__player", 100f, 100f, 8f, PlayerId: 0),
            new ThrowTarget("npc_1", 145f, 100f, 9f, PlayerId: -1)
        };
        var impacts = new List<ThrowImpact>();

        for (var i = 0; i < 60 && o.Moving; i++)
            ThrowPhysics.Step(o, 1f / 60f, t, (_, _) => false, targets, impacts);

        var hit = Assert.Single(impacts, i => i.Kind == ThrowImpactKind.Target);
        Assert.Equal("npc_1", hit.TargetId);
        Assert.True(hit.Broke);
        Assert.Equal(ThrowPhase.Gone, o.Phase);
    }

    [Fact]
    public void ThrowPhysics_SolidObjectBouncesOffWallAndSettlesToRest()
    {
        var t = new ThrowTuning();
        var barrel = new ThrowableDef
        {
            Id = "barrel",
            Weight = 15f,
            Damage = 28,
            Breaks = false,
            Bounce = 0.25f
        };
        var o = new ThrownObject(2, barrel, ThrowSource.Prop, "barrels") { X = 50f, Y = 50f, Z = t.HoldHeight };
        o.Hold(playerId: 0, npcId: null);
        var launch = ThrowPhysics.Aim(50f, 50f, t.HoldHeight, 140f, 50f, barrel.Weight, t);
        o.Release(launch, spin: 5f);

        var impacts = new List<ThrowImpact>();
        for (var i = 0; i < 240 && o.Moving; i++)
            ThrowPhysics.Step(o, 1f / 60f, t, (x, _) => x >= 80f, Array.Empty<ThrowTarget>(), impacts);

        Assert.Contains(impacts, i => i.Kind == ThrowImpactKind.Wall && !i.Broke);
        Assert.Equal(ThrowPhase.Resting, o.Phase);
        Assert.True(o.X < 80f);
    }

    [Fact]
    public void ThrowRules_DamageKnockdownAndPickNearestPreferFront()
    {
        var t = new ThrowTuning();
        var chair = new ThrowableDef { Id = "chair", Damage = 22, Knockback = 120f, Knockdown = 2.2f, Breaks = true, BreakSpeed = 130f };

        Assert.True(ThrowRules.Damage(chair, 200f, t) == 22);
        Assert.True(ThrowRules.Damage(chair, 80f, t) < 22);
        Assert.Equal(2.2f, ThrowRules.KnockdownSeconds(chair, 150f, t));
        Assert.Equal(0f, ThrowRules.KnockdownSeconds(chair, 40f, t));
        Assert.True(ThrowRules.Breaks(chair, 130f));
        Assert.False(ThrowRules.Breaks(chair, 100f));

        var behind = new LiftCandidate<string>("behind", 90f, 100f);
        var ahead = new LiftCandidate<string>("ahead", 112f, 100f);
        var picked = ThrowRules.PickNearest(new[] { behind, ahead }, 100f, 100f, faceX: 1f, faceY: 0f, reach: 20f);
        Assert.Equal("ahead", picked?.Thing);

        Assert.True(ThrowRules.NpcWantsToThrow(alerted: true, armed: false, cooldown: 0f, distanceToTarget: 80f, maxRange: 140f));
        Assert.False(ThrowRules.NpcWantsToThrow(alerted: true, armed: true, cooldown: 0f, distanceToTarget: 80f, maxRange: 140f));
    }

    [Fact]
    public void CarryLoad_HeldScaleSlowsHeavyObjectsDownToFloor()
    {
        Assert.Equal(1f, CarryLoad.HeldScale(0f));
        var light = CarryLoad.HeldScale(0.8f);
        var chair = CarryLoad.HeldScale(5.5f);
        var body = CarryLoad.HeldScale(65f);

        Assert.InRange(light, 0.94f, 0.99f);
        Assert.True(chair < light);
        Assert.Equal(CarryLoad.Floor, body);
    }

    [Fact]
    public void Npc_IsCarryableBodyAndBluntHitKnockdownWorkCleanly()
    {
        var map = new TileMap("test", 12, 12, 16, new int[144], new bool[144], 6, 6);
        var npc = new Npc("bystander", "", "Bystander", "test", 6, 6, 16, "", "steel", PanicKind.Flee, isBackground: true);
        Assert.False(npc.IsCarryableBody);
        Assert.False(npc.IsProneAlive);

        var combat = new CombatSystem(new CombatConfig(), new Dictionary<string, Weapon>(), (_, _) => false);
        var hit = combat.ApplyBluntNpcHit(npc, damage: 20, knockback: 110f, knockdownSeconds: 2.0f, dirX: 1f, dirY: 0f, ownerPlayerId: 0);
        Assert.True(hit);
        Assert.Equal(Npc.DefaultMaxHealth - 20, npc.Health.Current);
        Assert.True(npc.KnockdownTimer >= 1.99f);
        Assert.True(npc.IsCarryableBody);
        Assert.True(npc.IsProneAlive);
        Assert.Contains(combat.Events, e => e.Kind == CombatEventKind.NpcHit && e.WeaponId == "thrown");

        // While carried, IsCarryableBody becomes false so nobody double-lifts them.
        npc.BeingCarried = true;
        Assert.False(npc.IsCarryableBody);
        npc.BeingCarried = false;

        // NpcWorld ticks down KnockdownTimer and pauses AI until standing again.
        var world = new NpcWorld(new[] { npc }, _ => map);
        world.TickAll(12f, 2.2f, null, null, null);
        Assert.Equal(0f, npc.KnockdownTimer);
        Assert.False(npc.IsCarryableBody);

        // Knocked out by melee's consciousness model: carryable, and nobody to talk to.
        npc.Consciousness.KnockOut(10f, new OpenSandbox2D.Combat.Melee.DazeRules());
        Assert.True(npc.IsCarryableBody);
        Assert.False(npc.CanTalk);
    }
}
