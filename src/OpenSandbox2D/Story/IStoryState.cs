namespace OpenSandbox2D.Story;

/// <summary>
/// The slice of world state that story conditions read and missions write. Flags are the only
/// story state that is saved: missions, beats and cutscenes all record progress as flags.
/// </summary>
public interface IStoryState
{
    bool HasFlag(string flag);
    void SetFlag(string flag);
    void ClearFlag(string flag);

    /// <summary>Every flag set now. Mission replay uses it to clear wildcard patterns like <c>encounter_recwell_*</c>.</summary>
    IEnumerable<string> Flags => Array.Empty<string>();

    bool HasItem(string itemId, int minCount = 1);

    /// <summary>Item id in the (host) player's selected hotbar slot, or "" when the hand is empty.</summary>
    string HeldItem => "";

    /// <summary>Id of the map the (host) player stands on, or "" outside the world.</summary>
    string MapId { get; }

    int Day { get; }
    float Hour { get; }
    bool IsNpcDead(string npcId);

    /// <summary>The (host) player's position in tiles on <see cref="MapId"/> (centre of the body).</summary>
    float PlayerTileX => -1000f;

    float PlayerTileY => -1000f;

    /// <summary>Money in the wallet.</summary>
    int Cash => 0;

    /// <summary>A named counter (dialogue stats: fish caught, bread delivered, Grisha stories heard).</summary>
    int GetStat(string statId) => 0;

    void AddStat(string statId, int delta) { }
}
