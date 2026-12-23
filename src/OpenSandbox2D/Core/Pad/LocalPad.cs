namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Everything one local player's controller needs between frames: mapper state, cursor, aim, rumble and
/// which device they last used. Pure; the host feeds it raw reads and applies the results. One instance per
/// local player keeps the door open for controller N to drive local player N.
/// </summary>
public sealed class LocalPad
{
    public LocalPad(int localPlayer, float virtualWidth, float virtualHeight)
    {
        LocalPlayer = localPlayer;
        Cursor = new VirtualCursor(virtualWidth, virtualHeight);
    }

    public int LocalPlayer { get; }
    public PadIntentMapper Mapper { get; } = new();
    public VirtualCursor Cursor { get; }
    public TwinStickAim Aim { get; } = new();
    public RumbleMixer Rumble { get; } = new();
    public ActiveDeviceTracker Device { get; } = new();

    /// <summary>Physical controller slot (0..3), or -1 when none is assigned.</summary>
    public int Slot { get; set; } = -1;
    public string Name { get; set; } = "";
    public PadMode Mode { get; private set; } = PadMode.Play;
    public PadIntent Intent { get; private set; }

    public bool Connected => Mapper.Current.Connected;
    public bool UsingPad => Device.Device == InputDevice.Gamepad;

    /// <summary>Maps one frame. Returns true when the device in use changed.</summary>
    public bool Update(in PadSnapshot raw, bool keyboardMouseActivity, PadConfig config, PadMode mode, float dt)
    {
        Mode = mode;
        var intent = Mapper.Map(raw, config.Bindings, config.Tuning, mode, dt);
        var changed = Device.Update(keyboardMouseActivity, intent.Activity, raw.Connected);
        if (mode == PadMode.Cursor)
            Cursor.Update(intent.CursorX, intent.CursorY, config.Tuning.CursorSpeed, config.Tuning.CursorBoost, dt);
        else
            Aim.Update(intent.AimX, intent.AimY, intent.WalkX, intent.WalkY, config.Tuning, dt);
        Intent = intent;
        return changed;
    }
}
