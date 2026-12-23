using Microsoft.Xna.Framework.Input;
using OpenSandbox2D.Core.Pad;

namespace OpenSandbox2D.Core;

/// <summary>
/// The only place devices are read: keyboard, mouse and gamepads (MonoGame GamePad over SDL on DesktopGL).
/// Gamepads are exposed as pure <see cref="PadSnapshot"/>s; mapping them to intents happens in Core/Pad.
/// </summary>
public sealed class Input
{
    /// <summary>Controller slots polled for hot-plugging (local co-op tops out at four).</summary>
    public const int PadSlotCount = 4;

    private KeyboardState _current;
    private KeyboardState _previous;
    private MouseState _mouseCurrent;
    private MouseState _mousePrevious;
    private readonly PadSnapshot[] _pads = new PadSnapshot[PadSlotCount];
    private readonly bool[] _padConnected = new bool[PadSlotCount];
    private readonly string[] _padNames = new string[PadSlotCount];
    private readonly (float Low, float High)[] _vibration = new (float, float)[PadSlotCount];

    /// <summary>Debug: a scripted pad that replaces slot 0 while set (see <see cref="PadScript"/>).</summary>
    public PadSnapshot? SyntheticPad { get; set; }

    public void Update()
    {
        _previous = _current;
        _mousePrevious = _mouseCurrent;
        _current = Keyboard.GetState();
        _mouseCurrent = Mouse.GetState();
        ReadPads();
    }

    private void ReadPads()
    {
        for (var i = 0; i < PadSlotCount; i++)
        {
            if (i == 0 && SyntheticPad is { } fake)
            {
                _pads[0] = fake;
                _padConnected[0] = true;
                _padNames[0] = "Synthetic pad";
                continue;
            }

            GamePadState st;
            try
            {
                st = GamePad.GetState(i, GamePadDeadZone.None);
            }
            catch (Exception)
            {
                st = default;
            }

            var was = _padConnected[i];
            _padConnected[i] = st.IsConnected;
            if (st.IsConnected && (!was || string.IsNullOrEmpty(_padNames[i])))
                _padNames[i] = SafeName(i);
            _pads[i] = st.IsConnected ? ToSnapshot(st) : PadSnapshot.Disconnected;
        }
    }

    private static string SafeName(int i)
    {
        try
        {
            var caps = GamePad.GetCapabilities(i);
            return string.IsNullOrWhiteSpace(caps.DisplayName) ? "Controller" : caps.DisplayName;
        }
        catch (Exception)
        {
            return "Controller";
        }
    }

    private static PadSnapshot ToSnapshot(in GamePadState s)
    {
        var b = PadButton.None;
        if (s.Buttons.A == ButtonState.Pressed) b |= PadButton.A;
        if (s.Buttons.B == ButtonState.Pressed) b |= PadButton.B;
        if (s.Buttons.X == ButtonState.Pressed) b |= PadButton.X;
        if (s.Buttons.Y == ButtonState.Pressed) b |= PadButton.Y;
        if (s.Buttons.LeftShoulder == ButtonState.Pressed) b |= PadButton.LB;
        if (s.Buttons.RightShoulder == ButtonState.Pressed) b |= PadButton.RB;
        if (s.Buttons.Back == ButtonState.Pressed) b |= PadButton.Back;
        if (s.Buttons.Start == ButtonState.Pressed) b |= PadButton.Start;
        if (s.Buttons.LeftStick == ButtonState.Pressed) b |= PadButton.LS;
        if (s.Buttons.RightStick == ButtonState.Pressed) b |= PadButton.RS;
        if (s.DPad.Up == ButtonState.Pressed) b |= PadButton.DPadUp;
        if (s.DPad.Down == ButtonState.Pressed) b |= PadButton.DPadDown;
        if (s.DPad.Left == ButtonState.Pressed) b |= PadButton.DPadLeft;
        if (s.DPad.Right == ButtonState.Pressed) b |= PadButton.DPadRight;
        // MonoGame sticks are Y-up; the game works Y-down.
        return new PadSnapshot(
            true, b,
            s.ThumbSticks.Left.X, -s.ThumbSticks.Left.Y,
            s.ThumbSticks.Right.X, -s.ThumbSticks.Right.Y,
            s.Triggers.Left, s.Triggers.Right);
    }

    public PadSnapshot Pad(int slot) => slot >= 0 && slot < PadSlotCount ? _pads[slot] : PadSnapshot.Disconnected;

    public string PadName(int slot) => slot >= 0 && slot < PadSlotCount ? _padNames[slot] ?? "" : "";

    public IReadOnlyList<bool> PadsConnected => _padConnected;

    /// <summary>Sets controller motors (0..1). Calls SDL only when the level changes. False if unsupported.</summary>
    public bool SetVibration(int slot, float low, float high)
    {
        if (slot < 0 || slot >= PadSlotCount || (slot == 0 && SyntheticPad is not null))
            return false;
        var (l, h) = _vibration[slot];
        if (MathF.Abs(l - low) < 0.02f && MathF.Abs(h - high) < 0.02f)
            return true;
        _vibration[slot] = (low, high);
        try
        {
            return GamePad.SetVibration(slot, low, high);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// The keyboard or mouse was used this frame: a new key, a click, the wheel, or the mouse moving more
    /// than a couple of pixels (a resting hand on a trackpad should not steal prompts from the pad).
    /// </summary>
    public bool KeyboardMouseActivity
    {
        get
        {
            if (_current.GetPressedKeyCount() > 0)
            {
                foreach (var k in _current.GetPressedKeys())
                {
                    if (!_previous.IsKeyDown(k))
                        return true;
                }
            }

            var dx = _mouseCurrent.X - _mousePrevious.X;
            var dy = _mouseCurrent.Y - _mousePrevious.Y;
            return dx * dx + dy * dy > 9 ||
                   WasMousePressed(MouseButton.Left) || WasMousePressed(MouseButton.Right) || WheelNotches != 0;
        }
    }

    public bool IsDown(Keys key) => _current.IsKeyDown(key);

    public bool WasPressed(Keys key) =>
        _current.IsKeyDown(key) && _previous.IsKeyUp(key);

    public bool WasReleased(Keys key) =>
        _current.IsKeyUp(key) && _previous.IsKeyDown(key);

    /// <summary>Mouse wheel notches this frame (+1 = rolled away from the player).</summary>
    public int WheelNotches => (_mouseCurrent.ScrollWheelValue - _mousePrevious.ScrollWheelValue) / 120;

    public bool ShiftDown => _current.IsKeyDown(Keys.LeftShift) || _current.IsKeyDown(Keys.RightShift);

    public KeyboardState KeyboardState => _current;
    public MouseState MouseState => _mouseCurrent;

    public bool IsMouseDown(MouseButton button) => button switch
    {
        MouseButton.Left => _mouseCurrent.LeftButton == ButtonState.Pressed,
        MouseButton.Right => _mouseCurrent.RightButton == ButtonState.Pressed,
        _ => false
    };

    public bool WasMousePressed(MouseButton button) => button switch
    {
        MouseButton.Left =>
            _mouseCurrent.LeftButton == ButtonState.Pressed &&
            _mousePrevious.LeftButton == ButtonState.Released,
        MouseButton.Right =>
            _mouseCurrent.RightButton == ButtonState.Pressed &&
            _mousePrevious.RightButton == ButtonState.Released,
        _ => false
    };
}

public enum MouseButton
{
    Left,
    Right
}
