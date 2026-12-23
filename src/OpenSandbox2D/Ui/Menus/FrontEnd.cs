using OpenSandbox2D.Audio;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Save;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Menus;

/// <summary>What the pause card shows about the game in progress.</summary>
public readonly record struct SessionInfo(string Location, int Day, float Hour, int Cash, double PlaySeconds);

/// <summary>What the menus ask the game to do. Implemented by Game1; keeps menus free of game wiring.</summary>
public interface IFrontEndHost
{
    SaveStore Saves { get; }
    GameSettings Settings { get; }
    /// <summary>True while a game is running (pause menu), false on the title screen.</summary>
    bool InGame { get; }
    int? ActiveSlot { get; }
    bool HasUnsavedProgress { get; }
    SessionInfo Info { get; }
    void Resume();
    void NewGame(int slot, Story.GameMode mode, bool? freePlayPolice = null);
    void LoadGame(int slot);
    bool SaveGame(int slot);
    void QuitToTitle();
    void QuitGame();
    void SettingsChanged();
    /// <summary>The local player's game stats, for the Stats screen.</summary>
    Stats.StatsView StatsView { get; }
    /// <summary>In a world map with no cutscene running: "Get Unstuck" is available.</summary>
    bool CanUnstick { get; }
    /// <summary>Puts the player back where they came into the current map, clear of walls and props.</summary>
    void Unstick();

    // ---- Arena
    /// <summary>An Arena match is running: the pause menu offers "Leave Match".</summary>
    bool InArenaMatch { get; }
    /// <summary>LAN host: leaving ends the match for every player.</summary>
    bool LeavingArenaEndsItForAll { get; }
    /// <summary>Forfeit the match and walk back into the Arena lobby.</summary>
    void LeaveArenaMatch();

    // ---- Police
    /// <summary>Whether police are currently enabled (always false in Story mode; host-owned in LAN).</summary>
    bool PoliceEnabled { get; }
    /// <summary>True in solo or LAN-host Free Play, where the player can toggle police live.</summary>
    bool CanTogglePolice { get; }
    void SetFreePlayPolice(bool enabled);

    // ---- LAN (docs/lan.md)
    /// <summary>False for a LAN guest: the world is the host's, so there is nothing of yours to save.</summary>
    bool CanSave { get; }
    /// <summary>A free-play game is running and no LAN session is open.</summary>
    bool CanHostLan { get; }
    bool HostingLan { get; }
    bool IsLanGuest { get; }
    void HostLan();
    void StopHostingLan();
    /// <summary>Join screen open: listen for games on the LAN.</summary>
    void StartLanBrowse();
    void StopLanBrowse();
    void JoinLan(string address, int port = Net.NetProtocol.GamePort);
    IReadOnlyList<Net.LanSessionInfo> LanSessions { get; }
    /// <summary>"Connecting...", or why the last join failed.</summary>
    string? LanStatus { get; }
    string? LanBrowseError { get; }

    // ---- Achievements
    IReadOnlyList<Achievements.AchievementRow> AchievementRows { get; }

    // ---- Controller (Settings → Controller)
    /// <summary>Live controller tuning and button map; edit it, then call <see cref="PadConfigChanged"/>.</summary>
    Core.Pad.PadConfig PadConfig { get; }
    /// <summary>The connected controller's name, or null with none plugged in.</summary>
    string? ControllerName { get; }
    Core.Pad.PadStyle PadStyle { get; }
    /// <summary>The controller button that went down this frame (None if none), for remapping.</summary>
    Core.Pad.PadButton PadButtonsPressed { get; }
    /// <summary>Applies and saves the controller settings (saves/gamepad.json).</summary>
    void PadConfigChanged();
    /// <summary>Forgets the player's controller settings and goes back to the defaults.</summary>
    void ResetPadConfig();
}

public interface IMenuScreen
{
    /// <summary>Darken what is drawn below this screen.</summary>
    bool Dims { get; }
    void Update(in UiInput ui, FrontEnd fe);
    void DrawPixels(SpriteBatch sb, UiPainter p);
    void DrawText(in UiText t);
}

/// <summary>Stack of menu screens over the title scene or the paused world.</summary>
public sealed class FrontEnd
{
    private readonly List<IMenuScreen> _stack = new();
    private string? _flash;
    private float _flashTime;

    public FrontEnd(IFrontEndHost host, UiPainter paint, ISfxSink? sfx = null)
    {
        Host = host;
        Paint = paint;
        Sfx = sfx;
    }

    public ISfxSink? Sfx { get; }

    public IFrontEndHost Host { get; }
    public UiPainter Paint { get; }
    public bool IsOpen => _stack.Count > 0;
    public IMenuScreen? Top => _stack.Count > 0 ? _stack[^1] : null;

    public void Open(IMenuScreen root)
    {
        _stack.Clear();
        _stack.Add(root);
    }

    public void Push(IMenuScreen s)
    {
        _stack.Add(s);
        Sfx?.Play(WorldSfx.UiOpen, 0.7f);
    }

    public void Pop()
    {
        if (_stack.Count > 0)
            _stack.RemoveAt(_stack.Count - 1);
        Sfx?.Play(WorldSfx.UiClose, 0.7f);
    }

    public void Close() => _stack.Clear();

    public void Flash(string message)
    {
        _flash = message;
        _flashTime = 2.2f;
    }

    public void Update(in UiInput ui, float dt)
    {
        _flashTime = Math.Max(0f, _flashTime - dt);
        ButtonSet.Activated = () => Sfx?.Play(WorldSfx.UiClick, 0.8f);
        Top?.Update(in ui, this);
    }

    public void DrawPixels(SpriteBatch sb)
    {
        // only the top screen draws: text is a later pass, so a covered screen's labels would bleed through
        if (_stack.Count > 0)
        {
            var top = _stack[^1];
            if (top.Dims)
                MenuArt.Dim(sb, Paint, 0.5f);
            top.DrawPixels(sb, Paint);
        }

        if (_flashTime > 0f && _flash is not null)
            Paint.Panel(sb, FlashRect, PanelStyle.Plaque);
    }

    public void DrawText(in UiText t)
    {
        if (_stack.Count > 0)
            _stack[^1].DrawText(in t);
        if (_flashTime > 0f && _flash is not null)
        {
            var r = FlashRect;
            t.Draw(_flash, r.Center.X, r.Y + 4f, HudLayout.Body, Palette.Named("lamplight"), TextAlign.Center);
        }
    }

    private static Rectangle FlashRect => new(HudLayout.W / 2 - 60, HudLayout.H - 26, 120, 16);

    /// <summary>Slot thumbnails become sprites named <c>save_thumb_N</c> so the painter can draw them.</summary>
    public string? ThumbFor(SaveSlotInfo slot)
    {
        if (slot.Data?.Thumbnail is not { IsValid: true } thumb)
            return null;
        var id = $"save_thumb_{slot.Slot}";
        Paint.Sprites.Register(new SpriteDef(id, thumb.Width, thumb.Height, SaveThumbnail.ToPixels(thumb)));
        return id;
    }
}
