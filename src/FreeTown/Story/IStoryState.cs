namespace FreeTown.Story;

/// <summary>
/// The slice of world state that story conditions read and missions write. Flags are the only
/// story state that is saved: missions, beats and cutscenes all record progress as flags.
/// </summary>
public interface IStoryState
{
    bool HasFlag(string flag);
    void SetFlag(string flag);
    void ClearFlag(string flag);
    bool HasItem(string itemId, int minCount = 1);

    /// <summary>Id of the map the (host) player stands on, or "" outside the world.</summary>
    string MapId { get; }

    int Day { get; }
    float Hour { get; }
    bool IsNpcDead(string npcId);
}
