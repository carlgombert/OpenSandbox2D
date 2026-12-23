namespace OpenSandbox2D.Core.Pad;

/// <summary>
/// Which physical controller slot drives which local player. Local player N takes the N-th connected
/// controller, so unplugging pad 0 lets pad 1 take over solo play, and later split-screen can ask for
/// player 1, 2, 3 without changing the input path.
/// </summary>
public static class PadSlots
{
    public static int SlotFor(int localPlayer, IReadOnlyList<bool> connected)
    {
        var n = 0;
        for (var i = 0; i < connected.Count; i++)
        {
            if (!connected[i])
                continue;
            if (n == localPlayer)
                return i;
            n++;
        }

        return -1;
    }
}
