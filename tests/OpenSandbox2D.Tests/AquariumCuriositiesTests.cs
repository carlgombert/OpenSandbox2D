using OpenSandbox2D.Aquarium;
using Xunit;

namespace OpenSandbox2D.Tests;

/// <summary>The jelly theatre, the garden eel colony and the electric eel.</summary>
public sealed class AquariumCuriositiesTests
{
    private const float Dt = 1f / 60f;

    private static void Run(float seconds, Action step, Action? each = null)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            step();
            each?.Invoke();
        }
    }

    // ------------------------------------------------------------------ jellies
    private static SpeciesDef Jelly(string id, float beat = 0.7f, bool glows = false, float swirl = 10f) =>
        new(id, "s", id, SwimStyle.Drift, 9f, 0.8f, 0f, 1f, 1, 0f, 0f, beat, 24f, swirl, null, 0f, 0f, 0f, false,
            BodyKind.Jelly, glows);

    [Fact]
    public void Jellies_StayInTheTankAndGetCarriedRound()
    {
        const float w = 400f, h = 236f;
        var sim = new TankSim(w, h, new[] { new TankResident(Jelly("moon"), 30, Array.Empty<string>(), new SwimmerSize(16, 10)) }, 3);
        var angles = new float[sim.Swimmers.Count];
        var turned = new float[sim.Swimmers.Count];
        for (var i = 0; i < angles.Length; i++)
            angles[i] = MathF.Atan2(sim.Swimmers[i].Y - h / 2f, sim.Swimmers[i].X - w / 2f);

        Run(120f, () => sim.Update(Dt), () =>
        {
            for (var i = 0; i < sim.Swimmers.Count; i++)
            {
                var s = sim.Swimmers[i];
                Assert.InRange(s.X, s.Width / 2f - 0.01f, w - s.Width / 2f + 0.01f);
                Assert.InRange(s.Y, s.Height / 2f - 0.01f, h - s.Height / 2f + 0.01f);
                var a = MathF.Atan2(s.Y - h / 2f, s.X - w / 2f);
                var d = a - angles[i];
                if (d > MathF.PI) d -= MathF.PI * 2f;
                if (d < -MathF.PI) d += MathF.PI * 2f;
                turned[i] += d;
                angles[i] = a;
            }
        });

        // the current goes one way round, so on balance the jellies circle with it
        Assert.True(turned.Average() > MathF.PI, $"jellies only circled {turned.Average():0.00} rad on average");
    }

    [Fact]
    public void Jellies_PulseUpward_RatherThanSinkingToTheFloor()
    {
        // no current: pulsing must beat sinking between beats, so they climb and don't pile up on the floor
        const float h = 300f;
        var sim = new TankSim(400f, h, new[] { new TankResident(Jelly("moon", swirl: 0f), 20, Array.Empty<string>(), new SwimmerSize(16, 10)) }, 1);
        var start = sim.Swimmers.Select(s => s.Y).ToArray();
        var climbed = new bool[start.Length];
        Run(60f, () => sim.Update(Dt), () =>
        {
            for (var i = 0; i < start.Length; i++)
                climbed[i] |= sim.Swimmers[i].Y < start[i] - 20f;
        });
        Assert.True(climbed.Count(c => c) >= start.Length / 2, $"only {climbed.Count(c => c)} jellies ever climbed");
        Assert.True(sim.Swimmers.Average(s => s.Y) < h * 0.8f, "the jellies sank to the floor");
    }

    [Fact]
    public void CrystalJellies_GlowWhenTheGlassIsTapped_MoonJelliesDoNot()
    {
        var sim = new TankSim(400f, 236f, new[]
        {
            new TankResident(Jelly("crystal", glows: true), 6, Array.Empty<string>(), new SwimmerSize(18, 8)),
            new TankResident(Jelly("moon"), 6, Array.Empty<string>(), new SwimmerSize(16, 10))
        }, 5);
        Run(2f, () => sim.Update(Dt));
        var crystal = sim.Swimmers.First(s => s.Species.Glows);
        var moon = sim.Swimmers.First(s => !s.Species.Glows);
        var vx = crystal.Vx;
        sim.Startle(crystal.X + 10f, crystal.Y);
        sim.Startle(moon.X + 10f, moon.Y);
        Assert.True(crystal.Glow > 1f);
        Assert.Equal(0f, moon.Glow);
        Assert.True(crystal.Vx < vx, "the pressure wave should push the jelly away from the tap");
        Run(4f, () => sim.Update(Dt));
        Assert.Equal(0f, crystal.Glow);
    }

    // ------------------------------------------------------------------ garden eels
    private static GardenEelSim Colony(int seed = 1) => new(336f, 190f, 112f,
        new GardenEelDef(new[] { new GardenEelKind("spotted", "Spotted garden eel", 24), new GardenEelKind("splendid", "Splendid garden eel", 8) },
            new[] { "Udon", "Soba" }), seed);

    [Fact]
    public void GardenEels_AreSpreadOverTheSandInRows()
    {
        var sim = Colony();
        Assert.Equal(32, sim.Eels.Count);
        Assert.Equal(24, sim.Eels.Count(e => e.Look == "spotted"));
        Assert.All(sim.Eels, e =>
        {
            Assert.InRange(e.X, 0f, sim.Width);
            Assert.True(e.BaseY >= sim.SandY);
            Assert.InRange(e.Row, 0, 2);
        });
        Assert.Equal(2, sim.Eels.Count(e => e.Name is not null));
        // drawn back row first
        for (var i = 1; i < sim.Eels.Count; i++)
            Assert.True(sim.Eels[i - 1].Row <= sim.Eels[i].Row);
    }

    [Fact]
    public void GardenEels_DiveWhenTapped_AndTheFrightSpreads_ThenTheyComeBack()
    {
        var sim = Colony(2);
        Run(2f, () => sim.Update(Dt));
        var target = sim.Eels.Where(e => e.Row == 2).OrderBy(e => e.X).First();
        var far = sim.Eels.Where(e => MathF.Abs(e.X - target.X) > 200f).ToList();
        Assert.NotEmpty(far);
        sim.Startle(target.X, target.BaseY - 20f);
        Run(1.2f, () => sim.Update(Dt));
        Assert.Equal(GardenEelState.Hidden, target.State);
        Assert.Equal(0f, target.Out);
        var hidden = sim.Eels.Count(e => e.State is GardenEelState.Hidden or GardenEelState.Diving);
        Assert.True(hidden >= 3, $"only {hidden} eels hid");
        Assert.All(far, e => Assert.Equal(GardenEelState.Out, e.State));

        Run(30f, () => sim.Update(Dt), () => Assert.All(sim.Eels, e => Assert.InRange(e.Out, 0f, 1f)));
        Assert.All(sim.Eels, e => Assert.Equal(GardenEelState.Out, e.State));
    }

    [Fact]
    public void GardenEels_FaceIntoTheCurrent_AndCatchPlankton()
    {
        var sim = Colony(3);
        var snaps = 0;
        Run(90f, () => sim.Update(Dt), () =>
        {
            if (MathF.Abs(sim.Current) > 2f)
                Assert.All(sim.Eels, e => Assert.Equal(sim.Current > 0f ? -1 : 1, e.Facing));
            snaps += sim.Eels.Count(e => e.Snap >= 0.99f);
        });
        Assert.True(snaps > 0, "nobody ate anything");
    }

    // ------------------------------------------------------------------ electric eel
    private static ElectricEelSim Eel(int seed = 1) => new(332f, 190f, 168f, 600f, seed);

    [Fact]
    public void ElectricEel_BodyKeepsItsLengthAndStaysInTheWater()
    {
        var eel = Eel();
        Run(180f, () => eel.Update(Dt), () =>
        {
            for (var i = 0; i < ElectricEelSim.Segments; i++)
            {
                Assert.InRange(eel.BodyX(i), 2f, eel.Width - 2f);
                Assert.InRange(eel.BodyY(i), 2f, eel.FloorY - 2f);
                if (i == 0)
                    continue;
                var dx = eel.BodyX(i) - eel.BodyX(i - 1);
                var dy = eel.BodyY(i) - eel.BodyY(i - 1);
                Assert.InRange(MathF.Sqrt(dx * dx + dy * dy), ElectricEelSim.SegmentLength - 0.6f, ElectricEelSim.SegmentLength + 0.05f);
            }
        });
    }

    [Fact]
    public void ElectricEel_ComesUpToBreathe()
    {
        var eel = Eel(4);
        var moods = new HashSet<ElectricEelMood>();
        var topY = float.MaxValue;
        Run(120f, () => eel.Update(Dt), () =>
        {
            moods.Add(eel.Mood);
            topY = MathF.Min(topY, eel.HeadY);
        });
        Assert.Contains(ElectricEelMood.Gulp, moods);
        Assert.True(topY <= 6f);
    }

    [Fact]
    public void ElectricEel_TapNearbyGivesAFullDischarge_ThatFades()
    {
        var eel = Eel(5);
        Run(1f, () => eel.Update(Dt));
        Assert.InRange(eel.Volts, 0f, 20f);
        eel.Startle(eel.BodyX(10) + 8f, eel.BodyY(10));
        eel.Update(Dt);
        Assert.True(eel.Zapping);
        Assert.InRange(eel.Volts, 600f * 0.6f, 600f);
        Assert.True(eel.PeakVolts >= 600f * 0.86f);
        Run(1.5f, () => eel.Update(Dt));
        Assert.False(eel.Zapping);
        Assert.InRange(eel.Volts, 0f, 20f);
    }

    [Fact]
    public void ElectricEel_TapFarAwayOnlyTurnsIt()
    {
        var eel = Eel(6);
        Run(1f, () => eel.Update(Dt));
        var farX = eel.HeadX < eel.Width / 2f ? eel.Width - 4f : 4f;
        if (eel.DistanceTo(farX, 4f) < 80f)
            farX = eel.Width / 2f;
        eel.Startle(farX, 4f);
        eel.Update(Dt);
        Assert.False(eel.Zapping);
    }
}
