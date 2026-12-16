using OpenSandbox2D.Story;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui;

public enum MenuTab
{
    Bag,
    Journal,
    Map
}

/// <summary>A labelled spot on the map tab: a door, the ticket kiosk.</summary>
public readonly record struct MapPin(float TileX, float TileY, string LabelEn, bool Train);

/// <summary>An objective's marker on the current map, with the mission it belongs to.</summary>
public sealed record MapObjective(string MissionId, string TitleEn, string ObjectiveEn, ObjectiveMarker Marker, bool Tracked);

/// <summary>An active militia officer blip on the map radar.</summary>
public readonly record struct MapPoliceBlip(float TileX, float TileY, string NameEn, bool Alerted);

/// <summary>The militia's shared Last Known Position search perimeter on the map.</summary>
public readonly record struct MapSearchZone(float TileX, float TileY, float RadiusTiles);

/// <summary>The map picture for the current map, baked from the world renderer.</summary>
public interface IMinimapSource
{
    /// <summary>Map size in world pixels.</summary>
    int PixelWidth { get; }
    int PixelHeight { get; }

    /// <summary>The map shrunk by <paramref name="divisor"/> (1 = full size), or null until it is baked.</summary>
    Texture2D? Get(int divisor);
}

/// <summary>What the journal and map tabs show; rebuilt by the game each frame the menu is open.</summary>
public sealed record MenuContext
{
    public GameMode Mode { get; init; } = GameMode.FreePlay;
    /// <summary>A LAN game is on: missions (and their replays) are off.</summary>
    public bool LanActive { get; init; }
    public IReadOnlyList<JournalEntry> Journal { get; init; } = Array.Empty<JournalEntry>();
    /// <summary>Display name for an NPC id ("Notary Gruzin").</summary>
    public Func<string, string> NpcName { get; init; } = id => id;
    /// <summary>Where each active mission's next step happens ("Pavel, at the Station Hall"), by mission id.</summary>
    public IReadOnlyDictionary<string, string> WhereEn { get; init; } = new Dictionary<string, string>();

    public string MapId { get; init; } = "";
    public string PlaceEn { get; init; } = "";
    public int TileSize { get; init; } = 16;
    public float PlayerTileX { get; init; }
    public float PlayerTileY { get; init; }
    public IReadOnlyList<MapPin> Pins { get; init; } = Array.Empty<MapPin>();
    public IReadOnlyList<MapObjective> Objectives { get; init; } = Array.Empty<MapObjective>();
    public IReadOnlyList<MapPoliceBlip> PoliceBlips { get; init; } = Array.Empty<MapPoliceBlip>();
    public MapSearchZone? PoliceSearchZone { get; init; }
    public IMinimapSource? Minimap { get; init; }
}
