using OpenSandbox2D.Combat.Encounters;
using OpenSandbox2D.Minigames;

namespace OpenSandbox2D.Tests;

/// <summary>Leg day at the squat rack (Minigames/SquatSet) and the calm gym-goers it needs (encounter calmUntil).</summary>
public sealed class SquatSetTests
{
    private const float Step = 1f / 120f;

    /// <summary>Runs the bar forward until it is in the depth window (or the rep runs out).</summary>
    private static void SinkToWindow(SquatSet set)
    {
        for (var i = 0; i < 2000 && !set.InWindow && !set.Done; i++)
            set.Update(Step);
    }

    [Fact]
    public void StartsResting_PressIgnored()
    {
        var set = new SquatSet();
        Assert.True(set.Resting);
        Assert.Equal(0f, set.Depth01);
        Assert.Equal(RepResult.None, set.Press());
        Assert.Equal(0, set.Strikes);
    }

    [Fact]
    public void PressAtTheBottom_CountsARep()
    {
        var set = new SquatSet();
        SinkToWindow(set);
        Assert.True(set.InWindow);
        Assert.Equal(RepResult.Good, set.Press());
        Assert.Equal(1, set.Reps);
        Assert.Equal(0, set.Strikes);
        Assert.True(set.Resting);
    }

    [Fact]
    public void PressNearTheTop_IsShallow_AndTheRepKeepsGoing()
    {
        var set = new SquatSet();
        set.Update(0.45f + 0.05f); // out of the rest, barely moving
        Assert.False(set.InWindow);
        Assert.Equal(RepResult.Shallow, set.Press());
        Assert.Equal(1, set.Strikes);
        Assert.Equal(RepResult.None, set.Press()); // one press per rep
        Assert.Equal(1, set.Strikes);

        // the rest of that rep plays out without a second strike
        for (var i = 0; i < 600 && !set.Resting; i++)
            Assert.NotEqual(RepResult.Missed, set.Update(Step));
        Assert.Equal(1, set.Strikes);
        Assert.Equal(0, set.Reps);
    }

    [Fact]
    public void NoPress_IsAMissAtTheEndOfTheRep()
    {
        var set = new SquatSet();
        var missed = false;
        for (var i = 0; i < 1000 && !missed; i++)
            missed = set.Update(Step) == RepResult.Missed;
        Assert.True(missed);
        Assert.Equal(1, set.Strikes);
        Assert.Equal(RepResult.Missed, set.Last);
    }

    [Fact]
    public void Fatigue_SpeedsTheBarAndNarrowsTheWindow()
    {
        var set = new SquatSet(reps: 8, zone: 0.2f, zoneShrink: 0.012f, minZone: 0.09f);
        var cycle0 = set.CycleSeconds;
        var window0 = set.Window01;
        for (var r = 0; r < 3; r++)
        {
            SinkToWindow(set);
            Assert.Equal(RepResult.Good, set.Press());
        }

        Assert.True(set.CycleSeconds < cycle0);
        Assert.True(set.Window01 < window0);
        Assert.True(set.Window01 >= 0.09f);
    }

    [Fact]
    public void EightCleanReps_WinsTheSet()
    {
        var set = new SquatSet(reps: 8, strikes: 3);
        for (var r = 0; r < 8; r++)
        {
            SinkToWindow(set);
            Assert.Equal(RepResult.Good, set.Press());
        }

        Assert.True(set.Won);
        Assert.True(set.Done);
        Assert.False(set.Failed);
        Assert.Equal(100, set.Score);
        Assert.Equal(RepResult.None, set.Update(1f));
        Assert.Equal(RepResult.None, set.Press());
    }

    [Fact]
    public void ThreeStrikes_FailsTheSet()
    {
        var set = new SquatSet(reps: 8, strikes: 3);
        for (var i = 0; i < 20000 && !set.Done; i++)
            set.Update(Step);
        Assert.True(set.Failed);
        Assert.False(set.Won);
        Assert.Equal(3, set.Strikes);
        Assert.Equal(0, set.Score);
    }

    [Fact]
    public void EncounterGroup_ParsesCalmUntilAndFacing()
    {
        const string json = """
        { "encounters": [ {
          "id": "gym", "map": "interior_recwell",
          "groups": [ {
            "id": "regulars",
            "calmUntil": { "flag": "brawl" },
            "defaults": { "facing": "north" },
            "members": [ { "at": [4, 6] }, { "at": [8, 6], "facing": "west" } ]
          }, {
            "id": "late", "after": "regulars",
            "members": [ { "at": [1, 1] } ]
          } ]
        } ] }
        """;
        var def = EncounterCatalog.Parse(json, "test").Find("gym")!;
        var calm = def.Groups[0];
        Assert.NotNull(calm.CalmUntil);
        Assert.Equal("north", calm.Members[0].Facing);
        Assert.Equal("west", calm.Members[1].Facing);
        Assert.Null(def.Groups[1].CalmUntil);
        Assert.Null(def.Groups[1].Members[0].Facing);
        Assert.Equal("encounter_gym_regulars_roused", def.GroupRousedFlag("regulars"));
    }

    [Theory]
    [InlineData("", false, false)]
    [InlineData("\"noPolice\": true,", true, true)]
    [InlineData("\"noPolice\": [\"interior_recwell\"],", true, false)]
    [InlineData("\"noPolice\": \"INTERIOR_RECWELL\",", true, false)]
    public void Mission_NoPolice_ParsesTrueOrMapIds(string field, bool inRec, bool inTown)
    {
        var json = $$"""
        { "id": "gym", "title": "Gym", {{field}}
          "objectives": [ { "id": "a", "en": "A", "done": { "flag": "x" } } ] }
        """;
        var m = OpenSandbox2D.Story.MissionDef.Parse(json, "test");
        Assert.Equal(inRec, m.HoldsPolice("interior_recwell"));
        Assert.Equal(inTown, m.HoldsPolice("town_center"));
    }
}
