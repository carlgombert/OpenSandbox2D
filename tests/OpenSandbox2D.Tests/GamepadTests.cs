using Microsoft.Xna.Framework;
using OpenSandbox2D.Core.Pad;
using OpenSandbox2D.Ui;
using OpenSandbox2D.Ui.Menus;

namespace OpenSandbox2D.Tests;

public class GamepadTests
{
    private static readonly PadTuning T = new();
    private const float Dt = 1f / 60f;

    private static void Near(float expected, float actual, float tol) =>
        Assert.InRange(actual, expected - tol, expected + tol);

    private static PadSnapshot Btn(PadButton b) => PadSnapshot.Neutral.With(b);

    // ------------------------------------------------------------------ deadzones

    [Fact]
    public void Stick_inside_radial_deadzone_is_zero()
    {
        Assert.Equal((0f, 0f), StickShaper.Shape(0.15f, 0.15f, 0.24f, 0.94f));
    }

    [Fact]
    public void Radial_deadzone_is_round_not_square()
    {
        // 0.2 on both axes is length 0.28: outside a 0.24 radial deadzone even though each axis is inside it.
        var (x, y) = StickShaper.Shape(0.2f, 0.2f, 0.24f, 0.94f);
        Assert.True(x > 0f && y > 0f);
        Near(x, y, 0.0001f);
    }

    [Fact]
    public void Outer_deadzone_saturates_to_unit_length()
    {
        var (x, y) = StickShaper.Shape(0.96f, 0f, 0.2f, 0.94f);
        Near(1f, x, 0.0001f);
        Near(0f, y, 0.0001f);
    }

    [Fact]
    public void Anti_deadzone_registers_the_first_nudge()
    {
        var (x, _) = StickShaper.Shape(0.2001f, 0f, 0.2f, 0.94f, antiDeadzone: 0.1f);
        Assert.True(x >= 0.1f - 1e-3f);
    }

    [Fact]
    public void Curve_makes_half_travel_finer_and_keeps_direction()
    {
        var (lx, ly) = StickShaper.Shape(0.4f, 0.3f, 0f, 1f, 0f, 1f);
        var (cx, cy) = StickShaper.Shape(0.4f, 0.3f, 0f, 1f, 0f, 2f);
        Assert.True(StickShaper.Length(cx, cy) < StickShaper.Length(lx, ly));
        Near(lx / ly, cx / cy, 0.001f);
    }

    // ------------------------------------------------------------------ bindings

    [Fact]
    public void Button_names_accept_xbox_playstation_and_aliases()
    {
        Assert.True(PadButtons.TryParse("Cross", out var a) && a == PadButton.A);
        Assert.True(PadButtons.TryParse("r2", out var rt) && rt == PadButton.RT);
        Assert.True(PadButtons.TryParse("L3", out var ls) && ls == PadButton.LS);
        Assert.True(PadButtons.TryParse("dpad-up", out var up) && up == PadButton.DPadUp);
        Assert.False(PadButtons.TryParse("Z", out _));
    }

    [Fact]
    public void Binding_table_overrides_defaults_and_reports_unknowns()
    {
        var errors = new List<string>();
        var b = PadBindings.FromTable(new Dictionary<string, string[]>
        {
            ["Fire"] = new[] { "RB", "RT" },
            ["Reload"] = Array.Empty<string>(),
            ["Teleport"] = new[] { "A" },
            ["Confirm"] = new[] { "Q" }
        }, errors);
        Assert.Equal(PadButton.RB | PadButton.RT, b[PadAction.Fire]);
        Assert.Equal(PadButton.None, b[PadAction.Reload]);
        Assert.Equal(PadButton.Y, b[PadAction.Inventory]); // untouched default
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void Config_round_trips_through_json()
    {
        var c = new PadConfig();
        c.Bindings.Set(PadAction.Pause, PadButton.Back | PadButton.Start);
        c.Tuning.AimAssist = false;
        var errors = new List<string>();
        var back = PadConfig.Parse(c.ToJson(), errors);
        Assert.Empty(errors);
        Assert.Equal(PadButton.Back | PadButton.Start, back.Bindings[PadAction.Pause]);
        Assert.False(back.Tuning.AimAssist);
    }

    [Fact]
    public void Shipped_gamepad_json_parses_cleanly_and_matches_code_defaults()
    {
        var path = Path.Combine(GamePathsRoot(), "content", "data", "gamepad.json");
        var errors = new List<string>();
        var cfg = PadConfig.Parse(File.ReadAllText(path), errors);
        Assert.Empty(errors);
        var defaults = PadBindings.Defaults();
        foreach (var a in PadActions.All)
            Assert.Equal(defaults[a], cfg.Bindings[a]);
    }

    private static string GamePathsRoot() => OpenSandbox2D.Core.GamePaths.Resolve().ContentRoot;

    // ------------------------------------------------------------------ mapper: play mode

    [Fact]
    public void Play_mode_maps_twin_stick_and_face_buttons()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        var s = PadSnapshot.Neutral with { LeftX = 1f, RightX = 0f, RightY = -1f, RightTrigger = 1f, Buttons = PadButton.X };
        var o = m.Map(s, b, T, PadMode.Play, Dt);
        Assert.Equal((1, 0), (o.MoveX, o.MoveY));
        Assert.True(o.AimY < -0.9f);
        Assert.True(o.Fire && o.Click && o.Hold);
        Assert.True(o.Reload);
        Assert.False(o.Undo); // X is right click only in menus
        Assert.True(o.Activity);
    }

    [Fact]
    public void Presses_are_edges_and_holds_are_levels()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        var held = PadSnapshot.Neutral with { RightTrigger = 1f, Buttons = PadButton.A };
        var first = m.Map(held, b, T, PadMode.Play, Dt);
        var second = m.Map(held, b, T, PadMode.Play, Dt);
        Assert.True(first.Confirm && first.Click);
        Assert.False(second.Confirm || second.Click);
        Assert.True(second.Fire && second.Hold);
    }

    [Fact]
    public void Trigger_has_hysteresis()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        Assert.False(m.Map(PadSnapshot.Neutral with { RightTrigger = 0.3f }, b, T, PadMode.Play, Dt).Fire);
        Assert.True(m.Map(PadSnapshot.Neutral with { RightTrigger = 0.4f }, b, T, PadMode.Play, Dt).Fire);
        Assert.True(m.Map(PadSnapshot.Neutral with { RightTrigger = 0.25f }, b, T, PadMode.Play, Dt).Fire);
        Assert.False(m.Map(PadSnapshot.Neutral with { RightTrigger = 0.1f }, b, T, PadMode.Play, Dt).Fire);
    }

    [Fact]
    public void Start_is_pause_and_cancel_but_B_never_pauses()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        var start = m.Map(Btn(PadButton.Start), b, T, PadMode.Play, Dt);
        m.Map(PadSnapshot.Neutral, b, T, PadMode.Play, Dt);
        var back = m.Map(Btn(PadButton.B), b, T, PadMode.Play, Dt);
        Assert.True(start.Pause && start.Cancel);
        Assert.True(back.Cancel && !back.Pause);
    }

    [Fact]
    public void Bumpers_scroll_hotbar_and_dpad_holds_world_shortcuts_in_play()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        Assert.Equal(1, m.Map(Btn(PadButton.RB), b, T, PadMode.Play, Dt).HotbarScroll);
        m.Map(PadSnapshot.Neutral, b, T, PadMode.Play, Dt);
        Assert.Equal(-1, m.Map(Btn(PadButton.LB), b, T, PadMode.Play, Dt).HotbarScroll);
        m.Map(PadSnapshot.Neutral, b, T, PadMode.Play, Dt);
        var up = m.Map(Btn(PadButton.DPadUp), b, T, PadMode.Play, Dt);
        Assert.True(up.DecorToggle);
        Assert.Equal(0, up.NavY); // no menu nav while walking
    }

    [Fact]
    public void Sprint_click_latches_until_the_stick_returns_to_centre()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        var walk = PadSnapshot.Neutral with { LeftX = 1f };
        Assert.True(m.Map(walk.With(PadButton.LS), b, T, PadMode.Play, Dt).Sprint);
        Assert.True(m.Map(walk, b, T, PadMode.Play, Dt).Sprint);
        Assert.False(m.Map(PadSnapshot.Neutral, b, T, PadMode.Play, Dt).Sprint);
        Assert.False(m.Map(walk, b, T, PadMode.Play, Dt).Sprint);
    }

    [Fact]
    public void Walk_stick_quantises_to_eight_directions_with_hysteresis()
    {
        var d = new StickDirection8();
        Assert.Equal((1, 0), d.Update(1f, 0f));
        // 25 degrees: past the 22.5 sector edge but inside hysteresis, so still east.
        var a = 25f * MathF.PI / 180f;
        Assert.Equal((1, 0), d.Update(MathF.Cos(a), MathF.Sin(a)));
        Assert.Equal((1, 1), d.Update(0.7f, 0.7f));
        Assert.Equal((0, -1), d.Update(0f, -1f));
        Assert.Equal((0, 0), d.Update(0f, 0f));
    }

    // ------------------------------------------------------------------ mapper: cursor mode

    [Fact]
    public void Cursor_mode_moves_cursor_with_left_stick_and_never_walks()
    {
        var m = new PadIntentMapper();
        var o = m.Map(PadSnapshot.Neutral with { LeftX = 1f }, PadBindings.Defaults(), T, PadMode.Cursor, Dt);
        Assert.Equal((0, 0), (o.MoveX, o.MoveY));
        Assert.True(o.CursorX > 0.9f);
    }

    [Fact]
    public void Cursor_mode_A_clicks_but_after_dpad_it_confirms_focus()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        m.Map(PadSnapshot.Neutral, b, T, PadMode.Cursor, Dt); // enter cursor mode
        var click = m.Map(Btn(PadButton.A), b, T, PadMode.Cursor, Dt);
        Assert.True(click.Click && !click.Confirm);
        m.Map(Btn(PadButton.DPadDown), b, T, PadMode.Cursor, Dt);
        m.Map(PadSnapshot.Neutral, b, T, PadMode.Cursor, Dt);
        var confirm = m.Map(Btn(PadButton.A), b, T, PadMode.Cursor, Dt);
        Assert.True(confirm.Confirm && !confirm.Click);
    }

    [Fact]
    public void Dpad_nav_repeats_after_a_delay()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        m.Map(PadSnapshot.Neutral, b, T, PadMode.Cursor, Dt);
        var steps = 0;
        for (var i = 0; i < 60; i++) // one second held
            steps += m.Map(Btn(PadButton.DPadDown), b, T, PadMode.Cursor, Dt).NavY;
        // one immediate step, then (1 - 0.38) / 0.09 ≈ 6 repeats
        Assert.InRange(steps, 6, 9);
    }

    [Fact]
    public void Held_button_across_a_mode_switch_does_not_fire_again()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        Assert.True(m.Map(Btn(PadButton.A), b, T, PadMode.Play, Dt).Confirm);
        var after = m.Map(Btn(PadButton.A), b, T, PadMode.Cursor, Dt);
        Assert.False(after.Click || after.Confirm);
    }

    [Fact]
    public void Right_stick_scrolls_lists_in_cursor_mode()
    {
        var m = new PadIntentMapper();
        var b = PadBindings.Defaults();
        m.Map(PadSnapshot.Neutral, b, T, PadMode.Cursor, Dt);
        Assert.Equal(1, m.Map(PadSnapshot.Neutral with { RightY = 1f }, b, T, PadMode.Cursor, Dt).HotbarScroll);
    }

    [Fact]
    public void Disconnected_pad_maps_to_nothing()
    {
        var o = new PadIntentMapper().Map(PadSnapshot.Disconnected with { Buttons = PadButton.A }, PadBindings.Defaults(), T, PadMode.Play, Dt);
        Assert.False(o.Confirm || o.Activity);
    }

    // ------------------------------------------------------------------ cursor, aim, assist

    [Fact]
    public void Virtual_cursor_moves_clamps_and_boosts()
    {
        var c = new VirtualCursor(480, 270);
        c.Warp(10, 10);
        c.Update(-1f, 0f, 200f, 1.7f, 1f);
        Assert.Equal(0f, c.X);
        c.Warp(0, 100);
        var before = c.X;
        c.Update(1f, 0f, 200f, 1f, 0.1f);
        Near(before + 20f, c.X, 0.001f);
        var boosted = new VirtualCursor(480, 270);
        boosted.Warp(0, 100);
        for (var i = 0; i < 60; i++)
            boosted.Update(1f, 0f, 100f, 2f, Dt);
        Assert.True(boosted.X > 100f * 1f + 5f); // faster than plain speed over the same second
    }

    [Fact]
    public void Twin_stick_aim_points_and_scales_with_deflection()
    {
        var aim = new TwinStickAim();
        var t = new PadTuning { AimSmoothing = 1000f };
        aim.Update(0f, 1f, 0f, 0f, t, Dt);
        Near(0f, aim.DirX, 0.01f);
        Near(1f, aim.DirY, 0.01f);
        Near(t.AimRadiusMax, aim.Radius, 0.5f);
        aim.Update(0f, 0f, 0f, 0f, t, Dt);
        Near(1f, aim.DirY, 0.01f); // released: aim stays put
        Assert.False(aim.Aiming);
    }

    [Fact]
    public void Idle_aim_swings_to_walking_direction_after_delay()
    {
        var aim = new TwinStickAim();
        aim.Reset(0f, -1f, 40f);
        for (var i = 0; i < 120; i++)
            aim.Update(0f, 0f, 1f, 0f, T, Dt);
        Assert.True(aim.DirX > 0.95f);
    }

    [Fact]
    public void Aim_assist_bends_a_few_degrees_toward_a_target_in_cone()
    {
        var targets = new List<AimTarget> { new(100f, 10f) }; // ~5.7 degrees below the aim line
        var (x, y) = AimAssist.Bend(0f, 0f, 1f, 0f, targets, T);
        var bent = MathF.Atan2(y, x) * 180f / MathF.PI;
        Assert.InRange(bent, 2f, T.AimAssistMaxBendDegrees + 0.01f);
        Near(1f, MathF.Sqrt(x * x + y * y), 0.001f);
    }

    [Fact]
    public void Aim_assist_ignores_targets_outside_cone_or_range_and_when_off()
    {
        var wide = new List<AimTarget> { new(100f, 50f) };
        Assert.Equal((1f, 0f), AimAssist.Bend(0f, 0f, 1f, 0f, wide, T));
        var far = new List<AimTarget> { new(500f, 5f) };
        Assert.Equal((1f, 0f), AimAssist.Bend(0f, 0f, 1f, 0f, far, T));
        var off = new PadTuning { AimAssist = false };
        Assert.Equal((1f, 0f), AimAssist.Bend(0f, 0f, 1f, 0f, new List<AimTarget> { new(100f, 5f) }, off));
    }

    // ------------------------------------------------------------------ device, glyphs, rumble, slots

    [Fact]
    public void Active_device_follows_last_input_and_drops_on_unplug()
    {
        var d = new ActiveDeviceTracker();
        Assert.True(d.Update(false, true, true));
        Assert.Equal(InputDevice.Gamepad, d.Device);
        Assert.False(d.Update(false, false, true));
        Assert.Equal(InputDevice.Gamepad, d.Device);
        d.Update(true, false, true);
        Assert.Equal(InputDevice.KeyboardMouse, d.Device);
        d.Update(false, true, true);
        d.Update(false, false, false);
        Assert.Equal(InputDevice.KeyboardMouse, d.Device);
    }

    [Fact]
    public void Prompt_glyphs_follow_bindings_and_controller_style()
    {
        var b = PadBindings.Defaults();
        Assert.Equal("A", PromptGlyphs.ForPad("Space", b, PadStyle.Xbox));
        Assert.Equal("Cross", PromptGlyphs.ForPad("Space", b, PadStyle.PlayStation));
        Assert.Equal("B", PromptGlyphs.ForPad("Esc", b, PadStyle.Xbox));
        Assert.Equal("LT", PromptGlyphs.ForPad("E", b, PadStyle.Xbox));
        Assert.Equal("Up", PromptGlyphs.ForPad("W", b, PadStyle.Xbox));
        Assert.Equal("1", PromptGlyphs.ForPad("1", b, PadStyle.Xbox)); // no pad equivalent: unchanged
        b.Set(PadAction.Confirm, PadButton.RB);
        Assert.Equal("R1", PromptGlyphs.ForPad("Space", b, PadStyle.PlayStation));
    }

    [Fact]
    public void Controller_style_detected_from_sdl_name()
    {
        Assert.Equal(PadStyle.PlayStation, PadGlyphs.Detect("PS5 Controller"));
        Assert.Equal(PadStyle.PlayStation, PadGlyphs.Detect("Sony DualSense"));
        Assert.Equal(PadStyle.Xbox, PadGlyphs.Detect("Xbox Wireless Controller"));
        Assert.Equal(PadStyle.Xbox, PadGlyphs.Detect(null));
    }

    [Fact]
    public void Rumble_pulses_on_shots_and_hits_then_stops()
    {
        var r = new RumbleMixer();
        r.Observe(0f, 0f, Dt);
        r.Observe(6f, 0f, Dt); // shotgun fired
        Assert.True(r.High > 0.5f);
        for (var i = 0; i < 30; i++)
            r.Observe(6f * MathF.Exp(-16f * Dt * (i + 1)), 0f, Dt); // recoil decays: no new pulse
        Assert.Equal(0f, r.High);
        r.Observe(0f, 1f, Dt); // player hit
        Assert.True(r.Low > 0.7f);
    }

    [Fact]
    public void Local_player_n_takes_the_nth_connected_pad()
    {
        var connected = new[] { false, true, false, true };
        Assert.Equal(1, PadSlots.SlotFor(0, connected));
        Assert.Equal(3, PadSlots.SlotFor(1, connected));
        Assert.Equal(-1, PadSlots.SlotFor(2, connected));
    }

    [Fact]
    public void Controls_sheet_matches_keyboard_row_count()
    {
        var rows = PadControlsSheet.Rows(PadBindings.Defaults(), PadStyle.Xbox);
        Assert.Equal(PadControlsSheet.RowCount, rows.Count);
        Assert.Contains(rows, r => r.Key == "X" && r.What.StartsWith("Reload"));
    }

    // ------------------------------------------------------------------ scripted pad (debug path)

    [Fact]
    public void Pad_script_parses_and_plays_a_tap()
    {
        Assert.True(PadScript.TryParse("wait 0.1; a; shot", out var s, out _));
        var states = new List<PadSnapshot>();
        var shots = 0;
        while (s.Advance(Dt, out var shot) is { } st)
        {
            states.Add(st);
            if (shot)
                shots++;
        }

        Assert.Contains(states, st => st.Down(PadButton.A));
        Assert.Equal(1, shots);
        Assert.False(PadScript.TryParse("jump 3", out _, out var err));
        Assert.Contains("jump", err);
    }

    // ------------------------------------------------------------------ end to end: pad -> menu

    private static UiInput ToUi(in PadIntent p, VirtualCursor c) =>
        new(c.X, c.Y, true, p.Click, p.Undo, -p.HotbarScroll, p.NavX, p.NavY, p.Confirm, p.Cancel);

    private static (ButtonSet Set, VirtualCursor Cursor, LocalPad Pad, PadConfig Cfg) Menu()
    {
        var set = new ButtonSet();
        set.Set(
            new[] { new MenuButton("continue", "Continue"), new MenuButton("settings", "Settings"), new MenuButton("quit", "Quit") },
            new[] { new Rectangle(200, 100, 80, 16), new Rectangle(200, 120, 80, 16), new Rectangle(200, 140, 80, 16) });
        var pad = new LocalPad(0, 480, 270);
        return (set, pad.Cursor, pad, new PadConfig());
    }

    private static string? Feed(ButtonSet set, LocalPad pad, PadConfig cfg, PadSnapshot s)
    {
        pad.Update(s, false, cfg, PadMode.Cursor, Dt);
        return set.Update(ToUi(pad.Intent, pad.Cursor));
    }

    [Fact]
    public void Synthetic_pad_navigates_a_menu_with_dpad_and_A()
    {
        var (set, _, pad, cfg) = Menu();
        pad.Cursor.Warp(10, 10); // cursor parked away from every button
        Assert.Null(Feed(set, pad, cfg, PadSnapshot.Neutral));
        Assert.Null(Feed(set, pad, cfg, Btn(PadButton.DPadDown)));
        Assert.Null(Feed(set, pad, cfg, PadSnapshot.Neutral));
        Assert.Null(Feed(set, pad, cfg, Btn(PadButton.DPadDown)));
        Assert.Null(Feed(set, pad, cfg, PadSnapshot.Neutral));
        Assert.Equal("quit", Feed(set, pad, cfg, Btn(PadButton.A)));
    }

    [Fact]
    public void Synthetic_pad_steers_cursor_onto_a_button_and_clicks_it()
    {
        var (set, cursor, pad, cfg) = Menu();
        cursor.Warp(240, 20);
        string? hit = null;
        // push the stick down until the cursor reaches "settings" (y 120..136)
        for (var i = 0; i < 240 && cursor.Y < 124; i++)
            hit ??= Feed(set, pad, cfg, PadSnapshot.Neutral with { LeftY = 1f });
        Assert.Null(hit);
        Feed(set, pad, cfg, PadSnapshot.Neutral);
        Assert.Equal("settings", Feed(set, pad, cfg, Btn(PadButton.A)));
    }

    [Fact]
    public void B_cancels_from_a_menu()
    {
        var (_, _, pad, cfg) = Menu();
        pad.Update(PadSnapshot.Neutral, false, cfg, PadMode.Cursor, Dt); // menu opened last frame
        pad.Update(Btn(PadButton.B), false, cfg, PadMode.Cursor, Dt);
        Assert.True(ToUi(pad.Intent, pad.Cursor).Cancel);
    }
}
