namespace OpenSandbox2D.Core.Pad;

public enum InputDevice
{
    KeyboardMouse,
    Gamepad
}

/// <summary>
/// Remembers which device the player used last, so prompts, the pointer and the OS cursor follow
/// whatever is in their hands. Ties go to the gamepad (a resting mouse can jitter; a pad press cannot).
/// </summary>
public sealed class ActiveDeviceTracker
{
    public InputDevice Device { get; private set; } = InputDevice.KeyboardMouse;

    /// <summary>Returns true when the device changed this frame.</summary>
    public bool Update(bool keyboardMouseActivity, bool padActivity, bool padConnected)
    {
        var before = Device;
        if (!padConnected)
            Device = InputDevice.KeyboardMouse;
        else if (padActivity)
            Device = InputDevice.Gamepad;
        else if (keyboardMouseActivity)
            Device = InputDevice.KeyboardMouse;
        return Device != before;
    }
}
