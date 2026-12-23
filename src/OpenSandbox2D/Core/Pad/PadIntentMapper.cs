namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Maps raw pad reads to <see cref="PadIntent"/> for one local player. Stateful (previous buttons, trigger
/// hysteresis, nav repeat, sprint latch), so keep one instance per controller.
/// <para>Play mode: left stick walks, right stick aims, D-pad holds world shortcuts.
/// Cursor mode: left stick moves the cursor, right stick scrolls, D-pad steps focus.</para>
/// </summary>
public sealed class PadIntentMapper
{
    private readonly StickDirection8 _walk = new();
    private readonly NavRepeat _navX = new();
    private readonly NavRepeat _navY = new();
    private readonly NavRepeat _scroll = new();
    private PadSnapshot _prev;
    private PadMode _lastMode = PadMode.Play;
    private bool _sprintLatched;
    private bool _dpadStyle;

    public PadSnapshot Current { get; private set; }
    /// <summary>Cursor mode: the D-pad was used more recently than the cursor stick.</summary>
    public bool DpadStyle { get; private set; }
    public PadSnapshot Previous => _prev;

    public PadIntent Map(in PadSnapshot raw, PadBindings bind, PadTuning t, PadMode mode, float dt)
    {
        var cur = raw.Connected
            ? PadTriggers.Digitize(raw, _prev.Buttons, t.TriggerPress, t.TriggerRelease)
            : PadSnapshot.Disconnected;
        var prev = _prev;
        if (mode != _lastMode)
        {
            // Buttons held across a mode switch must not fire again in the new mode (A that opened a
            // shop is not also a click inside it).
            prev = prev with { Buttons = prev.Buttons | cur.Buttons };
            _navX.Reset();
            _navY.Reset();
            _scroll.Reset();
            _sprintLatched = false;
            _dpadStyle = false;
            _lastMode = mode;
        }

        Current = cur;
        _prev = cur;
        var o = new PadIntent();
        if (!cur.Connected)
            return o;

        bool Pressed(PadAction a) => PadActions.Active(a, mode) && bind.Pressed(a, cur, prev);
        bool Down(PadAction a) => PadActions.Active(a, mode) && bind.Down(a, cur);

        o.Activity = (cur.Buttons & ~prev.Buttons) != 0 ||
                     StickShaper.Length(cur.LeftX, cur.LeftY) > t.ActivityThreshold ||
                     StickShaper.Length(cur.RightX, cur.RightY) > t.ActivityThreshold;

        o.Confirm = Pressed(PadAction.Confirm);
        o.Pause = Pressed(PadAction.Pause);
        o.Cancel = Pressed(PadAction.Cancel) || o.Pause;
        o.InventoryToggle = Pressed(PadAction.Inventory);
        o.MapToggle = Pressed(PadAction.Map);
        o.JournalToggle = Pressed(PadAction.Journal);

        if (mode == PadMode.Play)
            MapPlay(ref o, cur, t, dt, Pressed, Down);
        else
            MapCursor(ref o, cur, bind, t, dt, Pressed, Down);
        return o;
    }

    private void MapPlay(ref PadIntent o, in PadSnapshot cur, PadTuning t, float dt,
        Func<PadAction, bool> pressed, Func<PadAction, bool> down)
    {
        var (wx, wy) = StickShaper.Shape(cur.LeftX, cur.LeftY, t.MoveDeadzone, t.OuterDeadzone);
        (o.MoveX, o.MoveY) = _walk.Update(wx, wy);
        o.WalkX = wx;
        o.WalkY = wy;
        (o.AimX, o.AimY) = StickShaper.Shape(cur.RightX, cur.RightY, t.AimDeadzone, t.OuterDeadzone, t.AntiDeadzone, t.AimCurve);

        o.Fire = down(PadAction.Fire);
        o.Click = pressed(PadAction.Fire);
        o.Hold = down(PadAction.Fire) || down(PadAction.Confirm);
        o.Reload = pressed(PadAction.Reload);
        o.HotbarScroll = (pressed(PadAction.HotbarNext) ? 1 : 0) - (pressed(PadAction.HotbarPrev) ? 1 : 0);
        o.Surrender = pressed(PadAction.Use);
        o.InteractHeld = down(PadAction.Use);
        o.QuickMelee = pressed(PadAction.QuickMelee);
        o.Scoreboard = down(PadAction.Scoreboard);
        o.DecorToggle = pressed(PadAction.Decorate);
        o.Drop = pressed(PadAction.Drop);
        o.LoadoutSwap = pressed(PadAction.Loadout);
        o.ActivateStreak = pressed(PadAction.Killstreak);

        // Click-to-sprint: latches until the stick comes back to centre (holding a stick in is tiring).
        if (pressed(PadAction.Sprint))
            _sprintLatched = true;
        if (o.MoveX == 0 && o.MoveY == 0)
            _sprintLatched = false;
        o.Sprint = _sprintLatched || down(PadAction.Sprint);
    }

    private void MapCursor(ref PadIntent o, in PadSnapshot cur, PadBindings bind, PadTuning t, float dt,
        Func<PadAction, bool> pressed, Func<PadAction, bool> down)
    {
        (o.CursorX, o.CursorY) = StickShaper.Shape(cur.LeftX, cur.LeftY, t.CursorDeadzone, t.OuterDeadzone, t.AntiDeadzone, t.CursorCurve);

        var dx = (cur.Down(PadButton.DPadRight) ? 1 : 0) - (cur.Down(PadButton.DPadLeft) ? 1 : 0);
        var dy = (cur.Down(PadButton.DPadDown) ? 1 : 0) - (cur.Down(PadButton.DPadUp) ? 1 : 0);
        if (dx != 0 || dy != 0)
            _dpadStyle = true;
        else if (o.CursorX != 0f || o.CursorY != 0f)
            _dpadStyle = false;

        // A clicks under the cursor while the stick is steering, and confirms the focused item once the
        // D-pad has taken over, so it never activates two different things at once.
        DpadStyle = _dpadStyle;
        var a = o.Confirm;
        o.Click = a && !_dpadStyle;
        o.Confirm = a && _dpadStyle;
        o.Hold = down(PadAction.Confirm);
        o.Undo = pressed(PadAction.Undo);
        o.MenuTab = pressed(PadAction.MenuTab);
        o.QuickMove = down(PadAction.QuickMove);
        o.DecorRemove = pressed(PadAction.Remove);
        o.DecorRotate = pressed(PadAction.Rotate);
        o.Hit = pressed(PadAction.Hit);
        o.Double = pressed(PadAction.Double);

        o.NavX = _navX.Step(dx, dt, t.NavRepeatDelay, t.NavRepeatRate);
        o.NavY = _navY.Step(dy, dt, t.NavRepeatDelay, t.NavRepeatRate);

        // Right stick scrolls lists like the mouse wheel (down = +1, as HotbarScroll is -wheel).
        var sy = MathF.Abs(cur.RightY) > 0.5f ? Math.Sign(cur.RightY) : 0;
        o.HotbarScroll = _scroll.Step(sy, dt, t.NavRepeatDelay * 0.6f, t.NavRepeatRate);
    }
}
