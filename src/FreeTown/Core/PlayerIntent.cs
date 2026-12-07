namespace FreeTown.Core;

/// <summary>Per-player movement intent. Simulation never reads devices directly.</summary>
public readonly struct PlayerIntent
{
    public int PlayerId { get; }
    public int MoveX { get; }
    public int MoveY { get; }
    public bool Confirm { get; }

    public PlayerIntent(int playerId, int moveX, int moveY, bool confirm)
    {
        PlayerId = playerId;
        MoveX = moveX;
        MoveY = moveY;
        Confirm = confirm;
    }

    public static PlayerIntent None(int playerId) => new(playerId, 0, 0, false);
}
