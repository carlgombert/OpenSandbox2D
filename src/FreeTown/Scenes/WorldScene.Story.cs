using FreeTown.Audio;
using FreeTown.Core;
using FreeTown.Entities;

namespace FreeTown.Scenes;

/// <summary>A story spot the player can use on this map, as the world sees it.</summary>
public sealed record WorldSpot(string Id, float TileX, float TileY, float Radius, string PromptEn)
{
    public bool InReach(float playerTileX, float playerTileY) =>
        MathF.Abs(playerTileX - (TileX + 0.5f)) <= Radius && MathF.Abs(playerTileY - (TileY + 0.5f)) <= Radius;
}

/// <summary>
/// The story's hooks into the world: spots to use (deed, shelf, safe) and doors that stay shut.
/// The game decides what they are and what using them does; the scene only finds them and asks.
/// </summary>
public sealed partial class WorldScene
{
    private WorldSpot? _nearbySpot;
    private string? _readSpotText;
    private (float X, float Y) _readSpotFrom;

    /// <summary>Story spots shown on this map right now (story mode; null or empty in free play).</summary>
    public Func<IReadOnlyList<WorldSpot>>? StorySpots { get; set; }

    /// <summary>Why the door at (x, y) on this map will not open, or null when it opens.</summary>
    public Func<int, int, string?>? DoorLockText { get; set; }

    /// <summary>A short line at the top of the screen ("Locked. ..."), with the error blip.</summary>
    public void ShowNotice(string text, float seconds = 3.5f)
    {
        _vendorClosedNotice = text;
        _vendorClosedTimer = seconds;
        _sfx?.Play(WorldSfx.UiError);
    }

    /// <summary>
    /// Opens the reading panel with story text (what the player finds at a spot). It closes like a sign:
    /// confirm, or walk more than a tile and a half away.
    /// </summary>
    public void ShowReading(string text)
    {
        OpenRead(null);
        _readSpotText = text;
        _readSpotFrom = (_player.X, _player.Y);
    }

    private bool StillNearSpotReading()
    {
        var limit = _map.TileSize * 1.5f;
        return MathF.Abs(_player.X - _readSpotFrom.X) <= limit && MathF.Abs(_player.Y - _readSpotFrom.Y) <= limit;
    }

    private WorldSpot? FindNearbySpot()
    {
        if (StorySpots?.Invoke() is not { Count: > 0 } spots)
            return null;
        var ts = _map.TileSize;
        var px = (_player.X + Player.BodyWidth / 2f) / ts;
        var py = (_player.Y + Player.BodyHeight / 2f) / ts;
        return spots.FirstOrDefault(s => s.InReach(px, py));
    }
}
