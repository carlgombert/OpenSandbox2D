using OpenSandbox2D.Combat;
using OpenSandbox2D.Debug;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Save;
using OpenSandbox2D.Scenes;
using OpenSandbox2D.Story;
using OpenSandbox2D.Ui.Menus;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D;

/// <summary>
/// Title screen, pause menu and saving: the session lifecycle (new, load, save, autosave on sleep, quit)
/// and the settings the menus change. The menus themselves live in Ui/Menus.
/// </summary>
public partial class Game1 : IFrontEndHost
{
    // A story game starts where the prologue ends (the Administration hall). The first save lands here,
    // before the prologue beat fires, so quitting mid-prologue replays it on Continue.
    private const string StoryStartMap = "interior_admin";
    private const int StoryStartX = 11, StoryStartY = 10;
    private const float StoryStartHour = 6.6f;

    // Free play starts outside the station in the morning, like the sandbox always did.
    private const string FreeStartMap = "town_center";
    private const int FreeStartX = 40, FreeStartY = 14;
    private const float FreeStartHour = 8f;
    private const int StartingCash = 250;

    private SaveStore _saveStore = null!;
    private GameSettings _settings = new();
    private string _settingsPath = "";
    private FrontEnd _frontEnd = null!;
    private TitleSceneData _titleData = new();
    private LocationNames _locationNames = null!;
    private int? _activeSlot;
    private double _playSeconds;
    private double _playSecondsAtSave = -1;
    private bool _thumbPass;
    private SavedThumbnail? _pendingThumb;
    private float _fade;

    // ------------------------------------------------------------------ IFrontEndHost
    public SaveStore Saves => _saveStore;
    public GameSettings Settings => _settings;
    public bool InGame => _scenes.Current is WorldScene;
    public int? ActiveSlot => _activeSlot;

    public bool HasUnsavedProgress =>
        InGame && !IsLanGuest && (_playSecondsAtSave < 0 || _playSeconds - _playSecondsAtSave > 3.0);

    public SessionInfo Info => _scenes.Current is WorldScene w
        ? new SessionInfo(_locationNames.For(w.Map.Id), _clock.Day, _clock.Hour, _wallet.Balance, _playSeconds)
        : new SessionInfo("", _clock.Day, _clock.Hour, _wallet.Balance, _playSeconds);

    public void Resume() => _frontEnd.Close();

    public bool CanUnstick => InGame && !IsLanGuest && !_cutscene.Active && _scenes.Current is WorldScene;

    public void Unstick()
    {
        if (!CanUnstick || _scenes.Current is not WorldScene world)
            return;
        world.RespawnPlayerAtEntry();
        _log.Info($"Unstuck: player back at the entry of {world.Map.Id}");
    }

    public void QuitToTitle() => ShowTitle();

    public void QuitGame() => Exit();

    public void SettingsChanged()
    {
        ApplySettings();
        try
        {
            _settings.Save(_settingsPath);
        }
        catch (IOException ex)
        {
            _log.Error($"Settings save failed: {ex.Message}");
        }
    }

    public void NewGame(int slot, GameMode mode, bool? freePlayPolice = null)
    {
        LeaveLan();
        ResetSession(fresh: true);
        _mode = mode;
        _freePlayPolice = freePlayPolice ?? _settings.FreePlayPolice;
        _npcWorld.CastRespawnSeconds = _mode == GameMode.FreePlay ? NpcWorld.DefaultCastRespawnSeconds : 0f;
        SyncPoliceEnabled();
        _saveStore.ClearSession();
        var story = mode == GameMode.Story;
        _clock.Restore(1, story ? StoryStartHour : FreeStartHour);
        _calendar.SetOffset(0);
        SyncSeasonStage();
        ResetMarket();
        _npcWorld.TickAll(_clock.Hour, 0f, null, null, null);
        if (!EnterWorld(story ? StoryStartMap : FreeStartMap, story ? StoryStartX : FreeStartX, story ? StoryStartY : FreeStartY))
            return;
        _activeSlot = slot;
        _playSeconds = 0;
        if (story)
            _dialogueContext.SetFlag(StoryFlags.ProloguePending);   // only new story games get the prologue
        _log.Info($"New {GameModes.ToId(mode)} game in slot {slot}");
        // Build the character first; OnCharacterCreated saves the slot and starts the story.
        _wardrobe.OpenCreator();
    }

    public void LoadGame(int slot)
    {
        LeaveLan();
        if (_saveStore.TryRead(slot) is not { } data)
        {
            _frontEnd.Flash("That save can't be read");
            return;
        }

        ResetSession(fresh: false);
        _mode = GameModes.Parse(data.Mode);
        _freePlayPolice = data.PoliceEnabled ?? _settings.FreePlayPolice;
        _npcWorld.CastRespawnSeconds = _mode == GameMode.FreePlay ? NpcWorld.DefaultCastRespawnSeconds : 0f;
        SyncPoliceEnabled();
        _wallet.Set(data.Wallet);
        foreach (var st in data.Inventory)
        {
            if (Inventory.InRange(st.Slot) && st.Count > 0 && !string.IsNullOrWhiteSpace(st.Id))
                _inventory.Set(st.Slot, new ItemStack(st.Id, st.Count));
        }

        _inventory.SelectHotbar(data.SelectedHotbar);
        _dialogueContext.Restore(data.Flags, data.Stats);
        RestoreStats(data);
        _clock.Restore(data.Day, data.Hour);
        _calendar.SetOffset(data.CalendarOffset);
        SyncSeasonStage();
        if (data.Market is not null)
        {
            _market.LoadState(data.Market);
            _business?.LoadState(data.Businesses);
            SyncOwnershipDialogueFlags();
        }
        else
            ResetMarket();
        foreach (var id in data.DeadNpcs)
        {
            if (_npcWorld.Find(id) is { } npc)
                npc.Health.Damage(npc.Health.Max);
        }

        _npcWorld.SnapToSchedules(_clock.Hour, _storyState);
        _wardrobe.SetLook(data.Appearance is { } look ? FromSaved(look) : LegacyLook());
        RememberLook();
        _saveStore.LoadSessionFrom(slot);
        var (mapId, tileX, tileY) = IsArenaBattleground(data.MapId)
            ? (ArenaLobbyMapId, ArenaLobbyX, ArenaLobbyY)
            : (data.MapId, data.TileX, data.TileY);
        if (!EnterWorld(mapId, tileX, tileY))
            return;
        if (_scenes.Current is WorldScene loaded)
            loaded.Player.BodyDamage.SetSeveredLimbs((DismemberedParts)data.SeveredLimbs);
        _activeSlot = slot;
        _playSeconds = data.PlaySeconds;
        _playSecondsAtSave = _playSeconds;
        _log.Info($"Loaded slot {slot}: {data.MapId} day {data.Day} {data.Hour:0.0}");
    }

    public bool SaveGame(int slot)
    {
        if (IsLanGuest || _scenes.Current is not WorldScene world)
            return false;
        try
        {
            var data = CaptureSave(world);
            data.Thumbnail = _pendingThumb ?? CaptureThumbnail();
            _saveStore.Write(slot, data);
            _activeSlot = slot;
            _playSecondsAtSave = _playSeconds;
            _log.Info($"Saved slot {slot}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error($"Save failed (slot {slot}): {ex.Message}");
            return false;
        }
    }

    // ------------------------------------------------------------------ lifecycle
    private void InitFrontEnd()
    {
        // The harness writes into its own folder so screenshots never touch real saves.
        var root = _harness.RunMode == HarnessArgs.Mode.Interactive ? _savesDir : Path.Combine(_savesDir, "harness");
        _saveStore = new SaveStore(root);
        _settingsPath = Path.Combine(_savesDir, "settings.json");
        _settings = GameSettings.Load(_settingsPath);
        _freePlayPolice = _settings.FreePlayPolice;
        SyncPoliceEnabled();
        _locationNames = LocationNames.LoadFromFile(Path.Combine(_dataDir, "locations.json"));
        _titleData = TitleSceneData.LoadFromFile(Path.Combine(_dataDir, "title_scene.json"));
        _frontEnd = new FrontEnd(this, _uiPainter, _sfx);
        if (_harness.RunMode == HarnessArgs.Mode.Interactive)
            ApplySettings();
    }

    private void ShowTitle()
    {
        LeaveLan();
        CloseDesktopIfOpen();
        AbandonArena();
        _dialogue.Stop();
        CloseDesktopIfOpen();
        if (_cutscene.Active)
            _cutscene.Skip();
        if (_gameHud.IsBagOpen)
            _gameHud.CloseBag();
        if (_wardrobe.IsOpen)
            _wardrobe.Close();
        _activeSlot = null;
        _scenes.ChangeScene(new TitleScene(_sprites, _lightTextures, _titleData));
        _scenes.ApplyPending();
        _frontEnd.Open(new MainMenuScreen(_frontEnd));
        SyncCursorVisibility(forceSdl: true);
    }

    private void OpenPause()
    {
        if (_scenes.Current is not WorldScene || _frontEnd.IsOpen)
            return;
        _pendingThumb = CaptureThumbnail();
        _frontEnd.Open(new PauseScreen(_frontEnd));
        _sfx?.Play(Audio.WorldSfx.UiOpen, 0.7f);
    }

    /// <summary>Runs the title scene or the open pause menu. Returns true when the world must not update this frame.</summary>
    private bool UpdateFrontEnd(GameTime gameTime)
    {
        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _fade = Math.Max(0f, _fade - dt * 1.4f);
        if (!_frontEnd.IsOpen)
        {
            if (_scenes.Current is WorldScene && !_cutscene.Active)
                _playSeconds += dt;
            _pendingThumb = null;
            return false;
        }

        SyncCursorVisibility();
        var pointer = TryPointerVirtual(out var vx, out var vy);
        if (_scenes.Current is WorldScene world)
            world.CrosshairSuppressed = true;
        if (_scenes.Current is TitleScene title)
        {
            title.Pointer = pointer ? new Vector2(vx, vy) : null;
            _scenes.Update(gameTime, new Core.FrameInput(Core.PlayerIntent.None(0)));
        }

        _frontEnd.Update(MenuInput.From(_input, pointer, vx, vy, _pad.Intent), dt);
        return true;
    }

    private void AutosaveAfterSleep()
    {
        if (!_settings.AutosaveOnSleep || _activeSlot is not { } slot || _scenes.Current is not WorldScene)
            return;
        _pendingThumb = null;
        if (SaveGame(slot))
            _gameHud.Toast(new Core.HudToast("Game saved", "ui_moon"));
    }

    /// <summary>Back to a blank slate: cash, bag, flags, NPCs, open menus. The caller fills in a save or the starter kit.</summary>
    private void ResetSession(bool fresh)
    {
        _dialogue.Stop();
        CloseDesktopIfOpen();
        if (_cutscene.Active)
            _cutscene.Skip();
        if (_gameHud.IsBagOpen)
            _gameHud.CloseBag();
        if (_wardrobe.IsOpen)
            _wardrobe.Close();
        _frontEnd.Close();
        AbandonArena();

        _wallet.Set(StartingCash);
        _wardrobe.ResetLook();
        for (var i = 0; i < Inventory.Size; i++)
            _inventory.Set(i, null);
        _inventory.SelectHotbar(0);
        if (fresh)
            StarterKit.GiveTo(_inventory, StarterKit.LoadFromFile(Path.Combine(_dataDir, "starter_kit.json")));
        _dialogueContext.Restore(Array.Empty<string>(), new Dictionary<string, int> { ["intimidation"] = 0 });

        _npcs = NpcCatalog.LoadFromFile(Path.Combine(_dataDir, "npcs.json"));
        _npcWorld = new NpcWorld(_npcs, LookupMap, _stations, _social);
        AttachMilitiaNeural();
        _police.ResetAll(_npcWorld);
        ResetSoundtrackSession();
        ResetMarket();
        _mapCache.Clear();
        _story.ResetFocus();
        _freePlayStory.ResetFocus();
        _playSecondsAtSave = -1;
        _pendingThumb = null;
        ResetStats();
    }

    private bool EnterWorld(string mapId, int tileX, int tileY)
    {
        try
        {
            var map = MapLoader.LoadFromFile(Path.Combine(_mapsDir, $"{mapId}.json"), _props.Defs);
            _scenes.ChangeScene(CreateWorldScene(map, tileX, tileY));
            _scenes.ApplyPending();
            SyncLightingFromClock();
            _frontEnd.Close();
            _fade = 1f;
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"Enter world failed ({mapId}): {ex.Message}");
            _frontEnd.Flash("Could not open that place");
            ShowTitle();
            return false;
        }
    }

    private SaveData CaptureSave(WorldScene world)
    {
        var tile = world.PlayerTile;
        // Mid-match: the match isn't saved, so resume in the Arena lobby in your own clothes, healed.
        var inArena = _arenaMatch is not null || IsArenaBattleground(world.Map.Id);
        var mapId = inArena ? ArenaLobbyMapId : world.Map.Id;
        if (inArena)
            tile = new Point(ArenaLobbyX, ArenaLobbyY);
        var data = new SaveData
        {
            SavedAtUtc = DateTime.UtcNow,
            PlaySeconds = _playSeconds,
            Day = _clock.Day,
            Hour = _clock.Hour,
            CalendarOffset = _calendar.Offset,
            MapId = mapId,
            TileX = tile.X,
            TileY = tile.Y,
            LocationName = _locationNames.For(mapId),
            Mode = GameModes.ToId(_mode),
            PoliceEnabled = _mode == GameMode.FreePlay ? _freePlayPolice : false,
            Health = inArena ? Player.DefaultMaxHealth : world.Player.Health.Current,
            Wallet = _wallet.Balance,
            SeveredLimbs = inArena ? 0 : (int)world.Player.BodyDamage.SeveredLimbs,
            SelectedHotbar = _inventory.SelectedHotbar,
            Flags = _dialogueContext.Flags.OrderBy(f => f, StringComparer.Ordinal).ToList(),
            Stats = new Dictionary<string, int>(_dialogueContext.Stats),
            GameStats = CaptureStats(),
            DeadNpcs = _npcs
                .Where(n => n.IsDead && !n.IsDynamic && !(_mode == GameMode.FreePlay && n.IsCastCharacter))
                .Select(n => n.Id)
                .ToList(),
            Appearance = ToSaved(inArena ? _arenaSavedLook ?? _wardrobe.Look : _wardrobe.Look),
            Market = _market?.SaveState(),
            Businesses = _business?.SaveState()
        };
        for (var i = 0; i < Inventory.Size; i++)
        {
            if (_inventory[i] is { } st)
                data.Inventory.Add(new SavedStack { Slot = i, Id = st.Id, Count = st.Count });
        }

        return data;
    }

    /// <summary>Renders the world alone (no HUD, menus or sleep fade) and shrinks it to a palette thumbnail.</summary>
    private SavedThumbnail? CaptureThumbnail()
    {
        if (_scenes.Current is not WorldScene)
            return null;
        var hud = _hudState;
        _thumbPass = true;
        _hudState = null;
        try
        {
            DrawFrameToSceneTarget(includeHud: false);
            var px = new Color[VirtualWidth * VirtualHeight];
            _sceneTarget.GetData(px);
            return SaveThumbnail.FromFrame(px, VirtualWidth, VirtualHeight);
        }
        finally
        {
            _thumbPass = false;
            _hudState = hud;
        }
    }

    /// <summary>Baseline music balance scale (70% of raw soundtrack/venue mix so ambient and SFX breathe).</summary>
    public const float MusicBaselineGain = 0.70f;

    /// <summary>Computes effective music player gain from master Sound volume and Music volume settings.</summary>
    public static float ComputeMusicMasterVolume(GameSettings settings)
    {
        var s = settings.Clamped();
        return 0.875f * MusicBaselineGain * s.VolumeLevel * s.MusicVolumeLevel;
    }

    private void ApplySettings()
    {
        var s = _settings.Clamped();
        if (!InGame)
            _freePlayPolice = s.FreePlayPolice;
        if (_sfx is not null)
            _sfx.MasterVolume = 0.875f * s.VolumeLevel;
        if (_ambient is not null)
            _ambient.MasterVolume = 0.875f * s.VolumeLevel;
        var musicMaster = ComputeMusicMasterVolume(s);
        if (_music is not null)
            _music.MasterVolume = musicMaster;
        if (_soundtrack is not null)
            _soundtrack.MasterVolume = musicMaster;
        if (s.Fullscreen)
        {
            var mode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            _graphics.HardwareModeSwitch = false;
            _graphics.PreferredBackBufferWidth = mode.Width;
            _graphics.PreferredBackBufferHeight = mode.Height;
            _graphics.IsFullScreen = true;
        }
        else
        {
            _graphics.IsFullScreen = false;
            _graphics.PreferredBackBufferWidth = VirtualWidth * s.WindowScale;
            _graphics.PreferredBackBufferHeight = VirtualHeight * s.WindowScale;
        }

        _graphics.ApplyChanges();
        var client = Window.ClientBounds;
        var pp = GraphicsDevice.PresentationParameters;
        _log.Info($"Display: fullscreen={s.Fullscreen} client={client.Width}x{client.Height} backbuffer={pp.BackBufferWidth}x{pp.BackBufferHeight}");
        SyncCursorVisibility(forceSdl: true);
    }

    // ------------------------------------------------------------------ drawing
    private void DrawFrontEndPixels()
    {
        if (_fade <= 0f && !_frontEnd.IsOpen)
            return;
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp, blendState: BlendState.AlphaBlend);
        if (_fade > 0f)
            _spriteBatch.Draw(_sprites.WhitePixel, new Rectangle(0, 0, VirtualWidth, VirtualHeight), Rendering.Palette.Black * _fade);
        if (_frontEnd.IsOpen)
            _frontEnd.DrawPixels(_spriteBatch);
        _spriteBatch.End();
    }

    private void DrawFrontEndText(in Ui.UiText text)
    {
        if (_frontEnd.IsOpen)
            _frontEnd.DrawText(in text);
    }

    // ------------------------------------------------------------------ harness
    /// <summary><c>--menu title[:load|new|settings]</c>: stage the title screen instead of a map.</summary>
    private bool StageHarnessTitle()
    {
        if (_harness.Menu is not { } m || !m.StartsWith("title", StringComparison.Ordinal))
            return false;
        SeedHarnessSaves();
        ShowTitle();
        (_scenes.Current as TitleScene)?.SkipIntro();
        _fade = 0f;
        PushHarnessSub(m);
        return true;
    }

    /// <summary><c>--menu pause[:save|load|settings|controls|stats]</c>: open the pause menu over the staged map.</summary>
    private void StageHarnessPause()
    {
        if (_harness.Menu is not { } m || !m.StartsWith("pause", StringComparison.Ordinal))
            return;
        _playSeconds = 2 * 3600 + 13 * 60;
        SeedHarnessSaves();
        _activeSlot = 1;
        _playSecondsAtSave = _playSeconds - 60;
        OpenPause();
        PushHarnessSub(m);
    }

    private void PushHarnessSub(string menu)
    {
        var sub = menu.Contains(':') ? menu[(menu.IndexOf(':') + 1)..] : "";
        switch (sub)
        {
            case "load": _frontEnd.Push(new SlotsScreen(SlotsMode.Load, _frontEnd)); break;
            case "save": _frontEnd.Push(new SlotsScreen(SlotsMode.Save, _frontEnd)); break;
            case "new": _frontEnd.Push(new SlotsScreen(SlotsMode.NewGame, _frontEnd)); break;
            case "settings": _frontEnd.Push(new SettingsScreen(_frontEnd)); break;
            case "controller":
                _frontEnd.Push(new SettingsScreen(_frontEnd));
                _frontEnd.Push(new ControllerScreen(_frontEnd));
                break;
            case "bindings":
                _frontEnd.Push(new SettingsScreen(_frontEnd));
                _frontEnd.Push(new ControllerScreen(_frontEnd));
                _frontEnd.Push(new ControllerBindingsScreen(_frontEnd));
                break;
            case "achievements": _frontEnd.Push(new AchievementsScreen(_frontEnd)); break;
            case "stats":
                SeedHarnessStats();
                _frontEnd.Push(new StatsScreen(_frontEnd));
                break;
            case "controls":
                _frontEnd.Push(new SettingsScreen(_frontEnd));
                _frontEnd.Push(new ControlsScreen());
                break;
            case "confirm":
                _frontEnd.Push(new ConfirmScreen("Quit to the title screen?",
                    "Anything you did since your last save will be lost. Sleeping in a bed saves too.", "Quit", "Stay", () => { }, danger: true));
                break;
        }
    }

    /// <summary>Two sample saves with real thumbnails of the town and the flat, so slot screens have something to show.</summary>
    private void SeedHarnessSaves()
    {
        if (_saveStore.TryRead(1) is not null)
            return;
        var keep = _scenes.Current;
        foreach (var (slot, map, x, y, day, hour, cash) in new[]
                 {
                     (1, "town_center", 40, 16, 3, 14.4f, 1240),
                     (2, "interior_home", 6, 6, 7, 18.9f, 85)
                 })
        {
            if (!TryLoadWorld(map, out var w))
                continue;
            w.CenterCamera(x * 16, y * 16);
            _clock.Restore(day, hour);
            SyncLightingFromClock();
            var data = CaptureSave(w);
            data.TileX = x;
            data.TileY = y;
            data.Wallet = cash;
            data.PlaySeconds = day * 1500;
            data.SavedAtUtc = DateTime.UtcNow.AddHours(slot == 1 ? -2 : -26);
            data.Thumbnail = CaptureThumbnail();
            _saveStore.Write(slot, data);
        }

        _clock.Restore(1, _harness.Hour ?? 12f);
        if (_harness.Hour is { } h)
            _clock.SetHour(h);
        if (keep is not null)
        {
            _scenes.ChangeScene(keep);
            _scenes.ApplyPending();
        }

        SyncLightingFromClock();
    }

    /// <summary>The last character played (saves/appearance.json), else the default. Also covers saves from before looks were saved per slot.</summary>
    private Looks.PlayerAppearance LegacyLook() =>
        Looks.AppearanceStore.TryLoad(Looks.AppearanceStore.PathFor(_savesDir), 0, out var old) ? old : _wardrobe.DefaultLook;
}
