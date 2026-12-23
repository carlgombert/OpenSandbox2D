using OpenSandbox2D.Core.Pad;
using Xunit;

namespace OpenSandbox2D.Tests;

/// <summary>Settings → Controller: steps, limits, switches, remapping and saving.</summary>
public sealed class PadSettingsTests
{
    [Fact]
    public void Sliders_StepWithinTheirLimits()
    {
        var t = new PadTuning();
        Assert.Equal(100, PadSettings.Percent(t, PadOption.AimSensitivity));
        Assert.True(PadSettings.Step(t, PadOption.AimSensitivity, +1));
        Assert.Equal(1.1f, t.AimSensitivity, 0.001f);
        for (var i = 0; i < 30; i++)
            PadSettings.Step(t, PadOption.AimSensitivity, +1);
        Assert.Equal(200, PadSettings.Percent(t, PadOption.AimSensitivity));
        Assert.False(PadSettings.Step(t, PadOption.AimSensitivity, +1));   // at the top already

        for (var i = 0; i < 30; i++)
            PadSettings.Step(t, PadOption.MoveDeadzone, -1);
        Assert.Equal(4, PadSettings.Percent(t, PadOption.MoveDeadzone));
        Assert.Equal(0f, PadSettings.Fraction(t, PadOption.MoveDeadzone));
    }

    [Fact]
    public void CursorSpeed_IsAPercentOfTheDefault()
    {
        var t = new PadTuning();
        Assert.Equal(100, PadSettings.Percent(t, PadOption.CursorSpeed));
        PadSettings.SetFraction(t, PadOption.CursorSpeed, 1f);
        Assert.Equal(new PadTuning().CursorSpeed * 2f, t.CursorSpeed, 0.01f);
        Assert.Equal("200%", PadSettings.ValueText(t, PadOption.CursorSpeed));
    }

    [Fact]
    public void Dragging_SnapsToSteps()
    {
        var t = new PadTuning();
        Assert.True(PadSettings.SetFraction(t, PadOption.VibrationStrength, 0.52f));   // 10..100: 56.8 -> 60
        Assert.Equal(60, PadSettings.Percent(t, PadOption.VibrationStrength));
        Assert.False(PadSettings.SetFraction(t, PadOption.VibrationStrength, 0.53f));
    }

    [Fact]
    public void Switches_Flip()
    {
        var t = new PadTuning();
        Assert.Equal("On", PadSettings.ValueText(t, PadOption.Vibration));
        PadSettings.Step(t, PadOption.Vibration, 1);
        Assert.False(t.Rumble);
        PadSettings.Step(t, PadOption.AimAssist, -1);
        Assert.False(t.AimAssist);
        Assert.False(PadSettings.SetFraction(t, PadOption.AimAssist, 1f));
    }

    [Fact]
    public void EveryOption_HasALabel_AndEveryActionAName()
    {
        Assert.All(PadSettings.Options, o => Assert.False(string.IsNullOrWhiteSpace(PadSettings.Label(o))));
        // Every action reads as English, not an enum name like "HotbarPrev" or "QuickMove".
        Assert.All(PadSettings.Remappable, a =>
            Assert.DoesNotMatch("[a-z][A-Z]", PadSettings.ShortName(a)));
    }

    [Fact]
    public void Rebind_SwapsWithTheActionThatHadTheButton()
    {
        var b = PadBindings.Defaults();
        // Reload (X) onto RT, which shoots: shooting moves to X.
        var swapped = PadSettings.Rebind(b, PadAction.Reload, PadButton.RT);
        Assert.Equal(PadAction.Fire, swapped);
        Assert.Equal(PadButton.RT, b[PadAction.Reload]);
        Assert.Equal(PadButton.X, b[PadAction.Fire]);
        // Undo shares X but is a menu action: it keeps X.
        Assert.Equal(PadButton.X, b[PadAction.Undo]);
    }

    [Fact]
    public void Rebind_LeavesOtherScopesAlone_AndRejectsChords()
    {
        var b = PadBindings.Defaults();
        // LB is "hotbar left" on foot and "remove" in menus; binding Remove to LB again changes nothing else.
        Assert.Null(PadSettings.Rebind(b, PadAction.Remove, PadButton.LB));
        Assert.Equal(PadButton.LB, b[PadAction.HotbarPrev]);
        Assert.Null(PadSettings.Rebind(b, PadAction.Fire, PadButton.A | PadButton.B));
        Assert.Equal(PadButton.RT, b[PadAction.Fire]);
        // Confirm (both scopes) onto Y, the bag: the bag takes A.
        Assert.Equal(PadAction.Inventory, PadSettings.Rebind(b, PadAction.Confirm, PadButton.Y));
        Assert.Equal(PadButton.A, b[PadAction.Inventory]);
    }

    [Fact]
    public void FirstPressed_IsOnlyANewButton()
    {
        Assert.Equal(PadButton.None, PadSettings.FirstPressed(PadButton.A, PadButton.A));
        Assert.Equal(PadButton.B, PadSettings.FirstPressed(PadButton.A | PadButton.B, PadButton.A));
    }

    [Fact]
    public void ChangedSettings_SurviveASaveAndLoad()
    {
        var cfg = new PadConfig();
        PadSettings.Step(cfg.Tuning, PadOption.AimSensitivity, +1);
        PadSettings.Step(cfg.Tuning, PadOption.Vibration, 1);
        PadSettings.Rebind(cfg.Bindings, PadAction.Sprint, PadButton.LB);
        var path = Path.Combine(Path.GetTempPath(), $"pad-{Guid.NewGuid():N}.json");
        try
        {
            cfg.Save(path);
            var errors = new List<string>();
            var back = PadConfig.Load(new[] { path }, errors);
            Assert.Empty(errors);
            Assert.Equal(1.1f, back.Tuning.AimSensitivity, 0.001f);
            Assert.False(back.Tuning.Rumble);
            Assert.Equal(PadButton.LB, back.Bindings[PadAction.Sprint]);
            Assert.Equal(PadButton.LS, back.Bindings[PadAction.HotbarPrev]);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
