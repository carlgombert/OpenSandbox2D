using OpenSandbox2D.Story;
using OpenSandbox2D.World.Critters;

namespace OpenSandbox2D.Tests;

/// <summary>
/// Chickens: they peck and wander about their yard, bolt from a player who gets close, zigzag and tire, flap sideways
/// along a wall that stops them, and cower in a corner. A walking player can't run one down; a sprinting one can,
/// once it's puffed; E grabs one in reach, a bullet drops one.
/// </summary>
public sealed class CritterTests
{
    private static readonly string Content = Path.Combine(CutsceneRunnerTests.FindRepoRoot(), "content");

    private sealed class State : IStoryState
    {
        public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string MapId { get; set; } = "";
        public int Day { get; set; } = 1;
        public float Hour { get; set; } = 12f;
        public float PlayerTileX { get; set; }
        public float PlayerTileY { get; set; }
        public int Cash { get; set; }
        public bool HasFlag(string flag) => Flags.Contains(flag);
        public void SetFlag(string flag) => Flags.Add(flag);
        public void ClearFlag(string flag) => Flags.Remove(flag);
        public bool HasItem(string itemId, int minCount = 1) => false;
        public bool IsNpcDead(string npcId) => false;
        public int GetStat(string statId) => 0;
        public void AddStat(string statId, int delta) { }
    }

    private const float Walk = 70f / 16f;          // Player.Speed in tiles a second
    private const float Sprint = Walk * 1.48f;     // Player.SprintMultiplier

    private static FlockDef Def(int count = 1, float x = 40, float y = 40, float w = 4, float h = 4) =>
        CritterCatalog.Parse($$"""
            { "flocks": [ { "id": "hens", "map": "farm", "item": "chicken", "count": {{count}},
              "area": [{{x}}, {{y}}, {{w}}, {{h}}], "variants": ["white", "brown"],
              "walkSpeed": 0.9, "runSpeed": 6.8, "scare": 2.6, "scareSprint": 4.4, "stamina": 3.2, "reach": 0.95 } ] }
            """, "test").All[0];

    // an open field
    private static (float, float) Free(float x, float y, float dx, float dy) => (x + dx, y + dy);

    // a wall: nothing gets west of x = 10
    private static (float, float) WestWall(float x, float y, float dx, float dy) => (MathF.Max(10f, x + dx), y + dy);

    // a pen corner: walls west of x = 10 and north of y = 10
    private static (float, float) Corner(float x, float y, float dx, float dy) =>
        (MathF.Max(10f, x + dx), MathF.Max(10f, y + dy));

    // a one-tile nook: walls west, north and south
    private static (float, float) DeadEnd(float x, float y, float dx, float dy) =>
        (MathF.Max(10f, x + dx), Math.Clamp(y + dy, 9.95f, 10.05f));

    /// <summary>Chase the nearest one at <paramref name="speed"/> tiles a second, pressing E every frame. Seconds to a catch, or null.</summary>
    private static float? Chase(Flock flock, float px, float py, float speed, bool sprinting, float seconds, CritterMove move)
    {
        const float dt = 1f / 60f;
        for (var t = 0f; t < seconds; t += dt)
        {
            var target = flock.Critters.Where(c => c.Alive)
                .OrderBy(c => (c.X - px) * (c.X - px) + (c.Y - py) * (c.Y - py)).FirstOrDefault();
            if (target is null)
                return null;
            var dx = target.X - px;
            var dy = target.Y - py;
            var d = MathF.Sqrt(dx * dx + dy * dy);
            if (d > 0.01f)
                (px, py) = move(px, py, dx / d * speed * dt, dy / d * speed * dt);
            flock.Update(dt, px, py, sprinting, move);
            if (flock.TryCatch(px, py) is not null)
                return t;
        }

        return null;
    }

    [Fact]
    public void Catalog_ParsesAreaVariantsAndText_AndRunsOnlyWhileItsConditionHolds()
    {
        var cat = CritterCatalog.Parse("""
            { "flocks": [ { "id": "hens", "map": "farm", "item": "chicken", "area": [3, 14, 19, 11],
              "when": { "flag": "hunt" }, "freePlay": true, "goal": 3,
              "text": { "counter": "Chickens", "prompt": "Grab the chicken" } } ] }
            """, "test");
        var d = cat.All.Single();
        Assert.Equal((3f, 14f, 19f, 11f), (d.AreaX, d.AreaY, d.AreaW, d.AreaH));
        Assert.Equal(new[] { "" }, d.Variants);                    // no variants: one plain look
        Assert.Equal("critter_hens", d.Sprite);
        Assert.Equal(("Chickens", "Grab the chicken", 3), (d.CounterEn, d.PromptEn, d.Goal));
        Assert.True(d.ScareSprint >= d.Scare && d.RunSpeed >= d.WalkSpeed);
        Assert.True(d.InArea(3f, 14f) && !d.InArea(22f, 14f));

        var s = new State();
        Assert.Null(cat.ActiveFor("farm", s));
        s.SetFlag("hunt");
        Assert.Same(d, cat.ActiveFor("farm", s));
        Assert.Same(d, cat.ActiveFor("farm", s, storyMode: false));
        Assert.Null(cat.ActiveFor("beach", s));
        Assert.Throws<InvalidDataException>(() => CritterCatalog.Parse("""{ "flocks": [ { "id": "x", "map": "m", "item": "i" } ] }""", "t"));
    }

    [Fact]
    public void Spawn_InsideTheirArea_OnWalkableGround()
    {
        var flock = new Flock(Def(count: 12, x: 10, y: 10, w: 6, h: 6), seed: 3, walkable: (x, _) => x >= 13f);
        Assert.Equal(12, flock.Left);
        Assert.All(flock.Critters, c => Assert.True(c.X >= 13f && c.X < 16f && c.Y >= 10f && c.Y < 16f, $"{c.X},{c.Y}"));
        Assert.Equal(new[] { "white", "brown" }, flock.Critters.Take(2).Select(c => c.Variant));
    }

    [Fact]
    public void LeftAlone_TheyPeckAndWander_AndStayNearTheYard()
    {
        var flock = new Flock(Def(count: 8), seed: 5);
        var moved = false;
        for (var t = 0f; t < 120f; t += 0.05f)
        {
            flock.Update(0.05f, 0f, 0f, false, Free);              // the player is far away
            moved |= flock.Critters.Any(c => c.Moving);
            Assert.DoesNotContain(flock.Critters, c => c.Mode == CritterMode.Flee);
        }

        Assert.True(moved);
        Assert.All(flock.Critters, c => Assert.True(MathF.Abs(c.X - 42f) < 6f && MathF.Abs(c.Y - 42f) < 6f, $"strayed to {c.X},{c.Y}"));
    }

    [Fact]
    public void GetClose_TheyBolt_FartherWhenYouSprint()
    {
        var calm = new Flock(Def(), seed: 1);
        var c = calm.Critters[0];
        calm.Update(0.05f, c.X - 3.5f, c.Y, sprinting: false, Free);   // walking, 3.5 tiles off: fine
        Assert.NotEqual(CritterMode.Flee, c.Mode);
        calm.Update(0.05f, c.X - 3.5f, c.Y, sprinting: true, Free);    // sprinting at it: off it goes
        Assert.Equal(CritterMode.Flee, c.Mode);

        var x0 = c.X;
        for (var i = 0; i < 20; i++)
            calm.Update(0.05f, x0 - 2f, c.Y, sprinting: false, Free);
        Assert.True(c.X > x0 + 2f, "ran away from the player");
    }

    [Fact]
    public void RunningCostsBreath_ThenItsWinded_ThenItRecovers()
    {
        var flock = new Flock(Def(), seed: 2);
        var c = flock.Critters[0];
        var t = 0f;
        while (c.Mode != CritterMode.Winded && t < 10f)
        {
            flock.Update(0.05f, c.X - 1.5f, c.Y, true, Free);           // a player right behind it the whole time
            t += 0.05f;
        }

        Assert.Equal(CritterMode.Winded, c.Mode);
        Assert.InRange(t, 3.0f, 3.6f);                                // stamina 3.2 s
        Assert.True(c.Stamina01 <= 0.05f);

        for (var i = 0; i < 200; i++)
            flock.Update(0.05f, 0f, 0f, false, Free);                   // left alone ten seconds
        Assert.NotEqual(CritterMode.Winded, c.Mode);
        Assert.True(c.Stamina01 > 0.9f);
    }

    [Fact]
    public void Walking_YouCantRunDownAFreshOne()
    {
        var flock = new Flock(Def(), seed: 4);
        var c = flock.Critters[0];
        Assert.Null(Chase(flock, c.X - 2.4f, c.Y, Walk, sprinting: false, seconds: 2.5f, Free));
    }

    [Fact]
    public void Sprinting_YouRunOneDown_WithinAFewSeconds()
    {
        for (var seed = 0; seed < 12; seed++)
        {
            var flock = new Flock(Def(), seed);
            var c = flock.Critters[0];
            var t = Chase(flock, c.X - 4f, c.Y, Sprint, sprinting: true, seconds: 12f, Free);
            Assert.NotNull(t);
            Assert.InRange(t!.Value, 0.8f, 8f);
        }
    }

    [Fact]
    public void AgainstAWall_ItFlapsSidewaysAlongIt()
    {
        var flock = new Flock(Def(x: 11, y: 40, w: 0.5f, h: 0.5f), seed: 6);
        var c = flock.Critters[0];
        c.PlaceAt(10.2f, 40f);
        var y0 = c.Y;
        var flapped = false;
        for (var i = 0; i < 10; i++)
        {
            flock.Update(0.05f, c.X + 1.5f, c.Y, true, WestWall);       // chased straight into the wall
            flapped |= c.Flap > 0f;
        }

        Assert.True(flapped);
        Assert.True(MathF.Abs(c.Y - y0) > 0.4f, "it got out along the wall");
    }

    [Fact]
    public void InADeadEnd_ItCowers_AndYouGrabIt()
    {
        var flock = new Flock(Def(x: 10, y: 10, w: 0.1f, h: 0.1f), seed: 7);
        var c = flock.Critters[0];
        c.PlaceAt(10f, 10f);
        for (var i = 0; i < 4; i++)
            flock.Update(0.05f, 11.2f, 10f, true, DeadEnd);            // chased into a nook it can't flap out of
        Assert.Equal(CritterMode.Winded, c.Mode);
        Assert.Null(flock.TryCatch(11.2f, 10f));                      // not quite in reach
        Assert.Same(c, flock.TryCatch(10.6f, 10f));
        Assert.False(c.Alive);
        Assert.Equal(0, flock.Left);
    }

    [Fact]
    public void InAnOpenCorner_ItFlapsOutAlongAWall()
    {
        var flock = new Flock(Def(x: 10, y: 10, w: 0.1f, h: 0.1f), seed: 9);
        var c = flock.Critters[0];
        c.PlaceAt(10f, 10f);
        flock.Update(0.05f, 11.2f, 11.2f, true, Corner);
        flock.Update(0.05f, 11.2f, 11.2f, true, Corner);
        Assert.Equal(CritterMode.Flee, c.Mode);
        Assert.True(c.Flap > 0f);
    }

    [Fact]
    public void Release_ItGetsAway_Shoot_ItsGone()
    {
        var flock = new Flock(Def(count: 2), seed: 8);
        var a = flock.Critters[0];
        var b = flock.Critters[1];
        Assert.Same(flock.InReach(a.X, a.Y), flock.TryCatch(a.X, a.Y));
        flock.Release(a);                                              // no room in the bag
        Assert.True(a.Alive);
        Assert.Equal(CritterMode.Flee, a.Mode);

        Assert.True(flock.Shoot(b.Id));
        Assert.False(flock.Shoot(b.Id));                               // only once
        Assert.False(b.Alive);
        Assert.Equal(1, flock.Left);
    }

    [Fact]
    public void Content_TheFarmChickens_HaveTheirMapItemAndArt()
    {
        var cat = CritterCatalog.LoadFromFile(Path.Combine(Content, "data", "critters.json"));
        var hens = cat.All.Single(f => f.Id == "farm_chickens");
        Assert.True(hens.FreePlay);
        Assert.Equal(3, hens.Goal);
        Assert.True(hens.Count > hens.Goal);
        var map = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Content, "maps", $"{hens.Map}.json"))).RootElement;
        var w = map.GetProperty("width").GetInt32();
        var h = map.GetProperty("height").GetInt32();
        Assert.True(hens.AreaX >= 1 && hens.AreaY >= 8 && hens.AreaX + hens.AreaW <= w - 1 && hens.AreaY + hens.AreaH <= h - 1);
        Assert.Contains($"\"{hens.ItemId}\"", File.ReadAllText(Path.Combine(Content, "data", "items.json")));
        foreach (var v in hens.Variants.Distinct())
            Assert.True(File.Exists(Path.Combine(Content, "sprites", $"{hens.Sprite}_{v}.sprite.json")), v);
    }
}
