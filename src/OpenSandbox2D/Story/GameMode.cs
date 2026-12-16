namespace OpenSandbox2D.Story;

/// <summary>
/// Story: the prologue, missions and beats run, and the world is locked the way the story says
/// (no trains until the 6:40 is fixed). Free play: no story at all and everything open, for
/// playing the sandbox while the story is still being written.
/// </summary>
public enum GameMode
{
    Story,
    FreePlay
}

public static class GameModes
{
    public const string StoryId = "story";
    public const string FreePlayId = "free";

    public static string ToId(GameMode mode) => mode == GameMode.Story ? StoryId : FreePlayId;

    /// <summary>Saves from before modes existed have no story progress, so they load as free play.</summary>
    public static GameMode Parse(string? id) =>
        string.Equals(id, StoryId, StringComparison.OrdinalIgnoreCase) ? GameMode.Story : GameMode.FreePlay;

    public static string LabelEn(GameMode mode) => mode == GameMode.Story ? "Story" : "Free play";
}

/// <summary>Flags the engine itself checks (as opposed to flags only content reads).</summary>
public static class StoryFlags
{
    /// <summary>Story mode: the ticket kiosk opens once Pavel has coal and finalizes the 6:40 (docs/story.md, chapter 2).</summary>
    public const string TrainRunning = "train_finalized";

    /// <summary>Set on a new story game; the prologue beat clears it.</summary>
    public const string ProloguePending = "prologue_pending";
}
