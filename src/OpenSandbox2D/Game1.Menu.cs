using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Story;
using OpenSandbox2D.Ui;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D;

/// <summary>
/// Player menu glue (bag · journal · map) and objective markers: builds the <see cref="MenuContext"/>
/// from the story and the world, bakes the map picture, and places the tracked objective's HUD marker.
/// </summary>
public partial class Game1
{
    private MapRouter _router = new(Array.Empty<MapLink>());
    private ObjectiveLocator _locator = null!;
    private Minimap _minimap = null!;
    private RenderTarget2D? _minimapChunk;

    private void LoadMenus()
    {
        _router = MapRouter.Load(_mapsDir, _stations.Stations);
        _locator = new ObjectiveLocator(_router, FindNpcSpot, id => _locationNames.For(id));
        _minimap = new Minimap(GraphicsDevice);
    }

    private bool TrainsRun => _mode == GameMode.FreePlay || _dialogueContext.HasFlag(StoryFlags.TrainRunning);

    private NpcSpot? FindNpcSpot(string id)
    {
        var npc = _npcs.FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));
        if (npc is null || npc.IsDead)
            return null;
        var ts = LookupMap(npc.MapId)?.TileSize ?? 16;
        return new NpcSpot(npc.MapId, (npc.X + Npc.BodyWidth / 2f) / ts, (npc.Y + Npc.BodyHeight / 2f) / ts, npc.NameEn);
    }

    private string NpcName(string id) =>
        _npcs.FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase))?.NameEn ?? id;

    /// <summary>I / J / M: open, switch or close the player menu. Returns true when a key was handled.</summary>
    private bool ToggleMenuFromKeys(in Core.PlayerIntent intent)
    {
        MenuTab? tab = intent.InventoryToggle ? MenuTab.Bag
            : intent.JournalToggle ? MenuTab.Journal
            : intent.MapToggle ? MenuTab.Map
            : null;
        if (tab is not { } t)
            return false;
        if (!_gameHud.IsBagOpen)
            RefreshMenuContext();
        DropFromBag(_gameHud.ToggleMenu(t));
        return true;
    }

    private void OpenMenuTab(MenuTab tab)
    {
        RefreshMenuContext();
        _gameHud.OpenMenu(tab);
    }

    /// <summary>Per frame while the menu is open: journal entries, pins and markers for the current map.</summary>
    private void RefreshMenuContext()
    {
        if (_scenes.Current is not WorldScene world)
            return;
        var map = world.Map;
        var journal = StoryRuns ? Journal.Build(Director, _storyState, replays: CanReplayMissions) : Array.Empty<JournalEntry>();

        var pins = new List<MapPin>();
        foreach (var door in map.Doors)
            pins.Add(new MapPin(door.X + 0.5f, door.Y + 0.5f, _locationNames.For(door.Target), Train: false));
        foreach (var st in _stations.Stations.Where(s => string.Equals(s.MapId, map.Id, StringComparison.OrdinalIgnoreCase)))
            pins.Add(new MapPin(st.TileX + 0.5f, st.TileY + 0.5f, TrainsRun ? "Ticket kiosk" : "Ticket kiosk (shut)", Train: true));

        var objectives = new List<MapObjective>();
        var where = new Dictionary<string, string>();
        foreach (var e in journal)
        {
            if (e.Current?.Target is { } target && WhereText(target) is { } w)
                where[e.Id] = w;
            if (e.Current is not { } o || _locator.Locate(o.Target, map.Id, TrainsRun) is not { } marker)
                continue;
            objectives.Add(new MapObjective(e.Id, e.Mission.TitleEn, o.TextEn, marker, e.Tracked));
        }

        var policeBlips = new List<MapPoliceBlip>();
        PopulateMapPoliceRadar(world, policeBlips, out var policeSearchZone);

        _gameHud.Menu = new MenuContext
        {
            Mode = _mode,
            LanActive = LanActive,
            Journal = journal,
            NpcName = NpcName,
            WhereEn = where,
            MapId = map.Id,
            PlaceEn = _locationNames.For(map.Id),
            TileSize = map.TileSize,
            PlayerTileX = (world.Player.X + Player.BodyWidth / 2f) / map.TileSize - 0.5f,
            PlayerTileY = (world.Player.Y + Player.BodyHeight / 2f) / map.TileSize - 0.5f,
            Pins = pins,
            Objectives = objectives,
            PoliceBlips = policeBlips,
            PoliceSearchZone = policeSearchZone,
            Minimap = _minimap
        };
    }

    /// <summary>Journal line for an objective's target: a place, or a person and the place they are now.</summary>
    private string? WhereText(ObjectiveTarget target)
    {
        if (target.Npc is { } id)
            return FindNpcSpot(id) is { } spot ? $"{spot.NameEn} · {_locationNames.For(spot.MapId)} right now" : null;
        return target.Map is { } map ? target.LabelEn is { } label ? $"{label} ({_locationNames.For(map)})" : _locationNames.For(map) : null;
    }

    /// <summary>The tracked objective's marker, in virtual pixels, for the HUD.</summary>
    private HudState WithObjectiveMarker(HudState state, MissionDef mission)
    {
        // no pin over a cutscene or a full-screen minigame (the squat rack's pin would sit on the lift)
        if (_scenes.Current is not WorldScene world || _cutscene.Active || world.IsMinigameOpen)
            return state;
        var open = StoryDirector.OpenObjectives(mission, _storyState);
        if (open.Count == 0 || _locator.Locate(open[0].Target, world.Map.Id, TrainsRun) is not { } m)
            return state;

        var ts = world.Map.TileSize;
        // NPC markers sit on the body centre: drop to the feet, float over the head.
        var groundY = m.TileY * ts + (m.FollowsNpc ? Npc.BodyHeight / 2f : 0f);
        var lift = m.FollowsNpc ? 30f : m.Kind == MarkerKind.Here ? 10f : 16f;
        var p = world.WorldToVirtual(m.TileX * ts, groundY);
        return state with { MarkerX = p.X, MarkerY = p.Y, MarkerLift = lift, MarkerLabelEn = m.LabelEn };
    }

    /// <summary>
    /// Map tab: render the whole map once through the world renderer (no people, no effects, daylight),
    /// one screen-sized chunk at a time, and hand the pixels to <see cref="Minimap"/>.
    /// </summary>
    private void BakeMinimapIfNeeded()
    {
        if (!_gameHud.IsBagOpen || _gameHud.ActiveTab != MenuTab.Map || _scenes.Current is not WorldScene world ||
            !_minimap.NeedsBake(world))
            return;

        var w = world.Map.PixelWidth;
        var h = world.Map.PixelHeight;
        var full = new Color[w * h];
        var chunk = new Color[VirtualWidth * VirtualHeight];
        _minimapChunk ??= new RenderTarget2D(GraphicsDevice, VirtualWidth, VirtualHeight);
        var (camX, camY) = (world.Camera.X, world.Camera.Y);
        world.OverviewPass = true;
        try
        {
            for (var cy = 0; cy < h; cy += VirtualHeight)
            for (var cx = 0; cx < w; cx += VirtualWidth)
            {
                world.Camera.SetTopLeft(cx, cy);
                GraphicsDevice.SetRenderTarget(_minimapChunk);
                GraphicsDevice.Clear(world.Map.Backdrop is null ? Palette.Black : Color.Transparent);
                _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
                world.DrawWorld(_spriteBatch);
                _spriteBatch.End();
                DrawBackdropForOverview(world, _minimapChunk);
                GraphicsDevice.SetRenderTarget(null);
                _minimapChunk.GetData(chunk);
                var cw = Math.Min(VirtualWidth, w - cx);
                for (var y = 0; y < VirtualHeight && cy + y < h; y++)
                    Array.Copy(chunk, y * VirtualWidth, full, (cy + y) * w + cx, cw);
            }
        }
        finally
        {
            world.OverviewPass = false;
            world.Camera.SetTopLeft(camX, camY);
        }

        _minimap.Store(world, full, w, h);
        _log.Info($"Map tab: baked {world.Map.Id} ({w}x{h})");
    }
}
