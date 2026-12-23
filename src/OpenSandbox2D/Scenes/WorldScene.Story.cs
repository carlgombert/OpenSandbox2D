using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Entities;

namespace OpenSandbox2D.Scenes;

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

/// <summary>Story prop swaps: the vault door that opens, the gate that is pulled shut.</summary>
public sealed partial class WorldScene
{
    private string? _storyPropsKey;
    private float _storyPropsTimer;

    /// <summary>A key that changes whenever the story's props on this map change (null: no story props).</summary>
    public Func<string>? StoryPropsKey { get; set; }

    /// <summary>The props of this map as the story has them, from the authored ones.</summary>
    public Func<IReadOnlyList<World.MapProp>, IReadOnlyList<World.MapProp>>? StoryPropsApply { get; set; }

    /// <summary>Whether a story-gated NPC is on stage now (null: everyone is).</summary>
    public Func<string, bool>? StoryNpcPresent { get; set; }

    /// <summary>A key over this map's story-gated NPCs that changes when one arrives or leaves.</summary>
    public Func<IEnumerable<string>, string>? StoryPresenceKey { get; set; }

    private string? _storyPresenceKey;

    /// <summary>Re-reads the story props now (after a cutscene sets a flag, before the next frame draws).</summary>
    public void RefreshStoryProps() => UpdateStoryProps(0f, force: true);

    private void UpdateStoryPresence()
    {
        if (StoryPresenceKey is null)
            return;
        var key = StoryPresenceKey(_npcWorld.OnMap(_map.Id).Select(n => n.Id));
        if (key == _storyPresenceKey)
            return;
        _storyPresenceKey = key;
        RefreshVisibleNpcs();
    }

    /// <summary>Key over business ownership props and owner-only office doors on this map (empty: none).</summary>
    public Func<string>? BusinessPropsKey { get; set; }

    /// <summary>Adds bought floor upgrades and owner-only office door props on top of the given props.</summary>
    public Func<IReadOnlyList<World.MapProp>, IReadOnlyList<World.MapProp>>? BusinessPropsApply { get; set; }

    /// <summary>The executive office doors that exist on this map right now (only once the business is owned).</summary>
    public Func<IReadOnlyList<World.Door>>? BusinessDoors { get; set; }

    private void UpdateStoryProps(float dt, bool force = false)
    {
        if ((StoryPropsKey is null || StoryPropsApply is null) && BusinessPropsKey is null)
            return;
        _storyPropsTimer -= dt;
        if (!force && _storyPropsTimer > 0f)
            return;
        _storyPropsTimer = 0.2f;
        UpdateStoryPresence();
        var bizKey = BusinessPropsKey?.Invoke() ?? "";
        var key = (StoryPropsKey?.Invoke() ?? "") + (bizKey.Length > 0 ? "#biz1:" + bizKey : "");
        if (key == _storyPropsKey)
            return;
        var first = _storyPropsKey is null;
        _storyPropsKey = key;
        if (first && !key.Contains('1'))
            return;

        _map.SetDynamicDoors(BusinessDoors?.Invoke() ?? Array.Empty<World.Door>());
        var objects = StoryPropsApply is not null ? StoryPropsApply(_map.BaseObjects) : _map.BaseObjects;
        if (BusinessPropsApply is not null)
            objects = BusinessPropsApply(objects);
        if (_liftedProps.Count > 0)
            objects = objects.Where(o => !IsLiftedProp(o)).ToList();   // a held or thrown chair stays out of its spot
        var boxes = new List<World.WorldSolidBox>();
        foreach (var o in objects)
        {
            if (o.Solid)
                boxes.Add(World.MapLoader.SolidBoxFor(o.PropId, o.X, o.Y, _props.Defs));
        }

        _map.ReplaceObjects(objects, boxes);
        _npcWorld.InvalidateMapNav(_map.Id);
        BakeMapShadow();
        BakeLights();       // a swapped or added prop may carry its own light (lamp_post_bright)
    }
}
