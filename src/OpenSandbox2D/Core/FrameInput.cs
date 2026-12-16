namespace OpenSandbox2D.Core;

public readonly struct FrameInput
{
    public PlayerIntent LocalPlayer { get; }

    public FrameInput(PlayerIntent localPlayer)
    {
        LocalPlayer = localPlayer;
    }
}
