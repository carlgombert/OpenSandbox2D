using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenSandbox2D.Arena;
using OpenSandbox2D.Core;
using OpenSandbox2D.Core.Pad;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Scenes;

namespace OpenSandbox2D;

/// <summary>
/// Gamepad glue: picks the controller for local player 0, decides between twin-stick play and the menu
/// cursor, resolves the pointer from whichever device is in use, drives rumble, hot-plug toasts and prompt
/// glyphs, and runs scripted pads for testing. All mapping logic is pure (Core/Pad).
/// </summary>
public partial class Game1
{
    /// <summary>Set to a <see cref="PadScript"/> to drive a synthetic controller from launch.</summary>
    private const string PadScriptEnv = "OPENSANDBOX_PAD_SCRIPT";

    private readonly LocalPad _pad = new(0, VirtualWidth, VirtualHeight);
    private readonly List<AimTarget> _aimTargets = new();
    private PadConfig _padConfig = new();
    private string _padUserPath = "";
    private PadScript? _padScript;
    private int _padSlotSeen = -1;
    private Vector2 _lastPointerV;
    private PadButton _padPrevButtons;
    private PadButton _padFreshButton;

    // ---- IFrontEndHost: Settings → Controller
    public PadConfig PadConfig => _padConfig;
    public string? ControllerName => _pad.Slot >= 0 ? (_pad.Name.Length > 0 ? _pad.Name : "Controller") : null;
    public PadStyle PadStyle => PromptGlyphs.Style;
    public PadButton PadButtonsPressed => _padFreshButton;

    public void PadConfigChanged()
    {
        PromptGlyphs.Bindings = _padConfig.Bindings;
        if (!_pad.UsingPad || !_padConfig.Tuning.Rumble)
            _pad.Rumble.Stop();
        try
        {
            _padConfig.Save(_padUserPath);
        }
        catch (IOException ex)
        {
            _log.Error($"gamepad.json: {ex.Message}");
        }
    }

    public void ResetPadConfig()
    {
        try
        {
            if (File.Exists(_padUserPath))
                File.Delete(_padUserPath);
        }
        catch (IOException ex)
        {
            _log.Error($"gamepad.json: {ex.Message}");
        }
        ReloadPadConfig();
    }

    private bool PadDrivesPointer => _pad.UsingPad && _pad.Connected;

    private void InitGamepad()
    {
        _padUserPath = Path.Combine(_savesDir, "gamepad.json");
        ReloadPadConfig();
        _console.OnPad = OnConsolePad;
        if (Environment.GetEnvironmentVariable(PadScriptEnv) is { Length: > 0 } script)
            _log.Info($"pad script: {StartPadScript(script)}");
    }

    private void ReloadPadConfig()
    {
        var errors = new List<string>();
        _padConfig = PadConfig.Load(new[] { _padUserPath, Path.Combine(_dataDir, "gamepad.json") }, errors);
        foreach (var e in errors)
            _log.Error($"gamepad.json: {e}");
        PromptGlyphs.Bindings = _padConfig.Bindings;
    }

    /// <summary>Before <see cref="Input.Update"/>: a running pad script stands in for controller slot 0.</summary>
    private void StepPadScript(float dt)
    {
        if (_padScript is null || _console.IsOpen)
            return;
        _input.SyntheticPad = _padScript.Advance(dt, out var shot);
        if (shot)
            _screenshots.Capture();
        if (_padScript.Done)
        {
            _padScript = null;
            _input.SyntheticPad = null;
            _log.Info("pad script finished");
        }
    }

    /// <summary>After <see cref="Input.Update"/>: map this frame's pad input for local player 0.</summary>
    private void UpdateGamepad(float dt)
    {
        var slot = PadSlots.SlotFor(_pad.LocalPlayer, _input.PadsConnected);
        if (slot != _padSlotSeen)
            OnPadSlotChanged(slot);

        var mode = ComputePadMode();
        var wasMode = _pad.Mode;
        var raw = _input.Pad(slot);
        // Unfocused window or console open: the pad stays connected but reads as untouched.
        if (raw.Connected && (!IsActive || _console.IsOpen))
            raw = PadSnapshot.Neutral;

        var kbm = IsActive && _input.KeyboardMouseActivity;
        var deviceChanged = _pad.Update(raw, kbm, _padConfig, mode, dt);
        var buttonsNow = _pad.Mapper.Current.Buttons;
        _padFreshButton = PadSettings.FirstPressed(buttonsNow, _padPrevButtons);
        _padPrevButtons = buttonsNow;

        if (mode == PadMode.Cursor && (wasMode != PadMode.Cursor || deviceChanged) && _pad.UsingPad)
            _pad.Cursor.Warp(_lastPointerV.X, _lastPointerV.Y);
        if (deviceChanged && !_pad.UsingPad)
            _pad.Rumble.Stop();

        PromptGlyphs.Device = _pad.UsingPad ? InputDevice.Gamepad : InputDevice.KeyboardMouse;
        UpdateRumble(dt);
    }

    private void OnPadSlotChanged(int slot)
    {
        var had = _padSlotSeen >= 0;
        var usingPad = _pad.UsingPad;
        _padSlotSeen = slot;
        _pad.Slot = slot;
        if (slot >= 0)
        {
            _pad.Name = _input.PadName(slot);
            PromptGlyphs.Style = PadGlyphs.Detect(_pad.Name);
            _log.Info($"controller connected: slot {slot} '{_pad.Name}' ({PromptGlyphs.Style})");
            if (_scenes.Current is WorldScene)
                _gameHud.Toast(new HudToast(had ? "Controller switched" : "Controller connected"));
            return;
        }

        _log.Info("controller disconnected");
        if (!had)
            return;
        if (_scenes.Current is WorldScene)
            _gameHud.Toast(new HudToast("Controller disconnected"));
        // Mid-fight with no hands on the keyboard: stop the world rather than leave the player helpless.
        if (usingPad && _padConfig.Tuning.PauseOnDisconnect && !LanActive && !_frontEnd.IsOpen &&
            _scenes.Current is WorldScene && !_cutscene.Active && !_dialogue.IsActive)
            OpenPause();
    }

    /// <summary>A cursor whenever a clickable screen is up (the same screens that show the OS mouse).</summary>
    private PadMode ComputePadMode()
    {
        var world = _scenes.Current as WorldScene;
        var cursor = PointerMap.ShouldShowOsCursor(
            windowActive: true,
            frontEndOpen: _frontEnd.IsOpen,
            consoleOpen: false,
            dialogueActive: _dialogue.IsActive,
            bagOpen: _gameHud.IsBagOpen,
            wardrobeOpen: _wardrobe.IsOpen || IsArenaModalOpen || (_arenaMatch?.Phase == ArenaMatchPhase.PostMatch),
            inWorld: world is not null,
            worldClickableUiOpen: world is { HasClickableUi: true });
        if (IsRoyaleRunning && (_arenaMatch?.Phase == ArenaMatchPhase.Warmup || _royaleMapOpen || _royaleBag is { IsOpen: true }))
            cursor = true; // landing map, match map, loot bag
        return cursor ? PadMode.Cursor : PadMode.Play;
    }

    /// <summary>
    /// Pointer in virtual pixels when the pad is the device in use: the menu cursor, or in play the
    /// twin-stick crosshair around the player (bent slightly by aim assist).
    /// </summary>
    private bool TryPadPointer(out float vx, out float vy)
    {
        vx = vy = 0f;
        if (!PadDrivesPointer)
            return false;
        if (_pad.Mode == PadMode.Cursor || _scenes.Current is not WorldScene world)
        {
            vx = _pad.Cursor.X;
            vy = _pad.Cursor.Y;
            return true;
        }

        var (ox, oy) = world.PadAimOrigin;
        var aim = _pad.Aim;
        var (dx, dy) = (aim.DirX, aim.DirY);
        if (aim.Aiming && _padConfig.Tuning.AimAssist)
        {
            var team = world.ArenaCombat.ArenaRules?.LocalTeam ?? 0;
            world.CollectAimTargets(_aimTargets, team, _police.IsWanted(0));
            (dx, dy) = AimAssist.Bend(ox, oy, dx, dy, _aimTargets, _padConfig.Tuning);
        }

        var screen = world.WorldToVirtual(ox + dx * aim.Radius, oy + dy * aim.Radius);
        vx = Math.Clamp(screen.X, 0f, VirtualWidth - 1f);
        vy = Math.Clamp(screen.Y, 0f, VirtualHeight - 1f);
        NotePointer(vx, vy); // a panel opened from here starts its cursor on the crosshair
        return true;
    }

    /// <summary>Remembers the last pointer the game used, so the menu cursor appears where the eye already is.</summary>
    private void NotePointer(float vx, float vy) => _lastPointerV = new Vector2(vx, vy);

    private void UpdateRumble(float dt)
    {
        if (_pad.Slot < 0)
            return;
        var t = _padConfig.Tuning;
        if (_scenes.Current is WorldScene world && _pad.UsingPad && t.Rumble)
        {
            var (recoil, hurt) = world.CombatFeedback;
            _pad.Rumble.Observe(recoil, hurt, dt, t.RumbleStrength);
        }
        else
        {
            _pad.Rumble.Observe(0f, 0f, dt);
            _pad.Rumble.Stop();
        }

        var paused = _frontEnd.IsOpen || !IsActive;
        _input.SetVibration(_pad.Slot, paused ? 0f : _pad.Rumble.Low, paused ? 0f : _pad.Rumble.High);
    }

    /// <summary>Screen-space arrow for the pad cursor, drawn last so text never covers it.</summary>
    private void DrawPadCursor(Rectangle dest)
    {
        if (!PadDrivesPointer || _pad.Mode != PadMode.Cursor || _console.IsOpen)
            return;
        var scale = Math.Max(1, dest.Width / VirtualWidth);
        var x = dest.X + (int)(_pad.Cursor.X * scale);
        var y = dest.Y + (int)(_pad.Cursor.Y * scale);
        // 7-row arrow: dark outline, light fill.
        ReadOnlySpan<int> rows = stackalloc int[] { 1, 2, 3, 4, 5, 6, 3, 2 };
        var px = _sprites.WhitePixel;
        var ink = Palette.Black;
        var fill = Palette.Named("ivory");
        for (var r = 0; r < rows.Length; r++)
        {
            var w = rows[r];
            var ox = r >= 6 ? r - 4 : 0;
            _spriteBatch.Draw(px, new Rectangle(x + (ox - 1) * scale, y + (r - 1) * scale, (w + 2) * scale, 3 * scale), ink);
        }

        for (var r = 0; r < rows.Length; r++)
        {
            var w = rows[r];
            var ox = r >= 6 ? r - 4 : 0;
            _spriteBatch.Draw(px, new Rectangle(x + ox * scale, y + r * scale, w * scale, scale), fill);
        }
    }

    private string StartPadScript(string text)
    {
        if (!PadScript.TryParse(text, out var script, out var error))
            return error;
        _padScript = script;
        return "pad script queued (runs while the console is closed)";
    }

    private string OnConsolePad(string[] args)
    {
        var sub = args.Length == 0 ? "status" : args[0].ToLowerInvariant();
        switch (sub)
        {
            case "status":
                return $"slot {_pad.Slot} '{_pad.Name}' style {PromptGlyphs.Style} device {_pad.Device.Device} " +
                       $"mode {_pad.Mode} cursor {_pad.Cursor.X:0},{_pad.Cursor.Y:0} script {(_padScript is null ? "none" : "running")}";
            case "run":
                return args.Length < 2 ? "usage: pad run <steps; ...>" : StartPadScript(string.Join(' ', args[1..]));
            case "stop":
                _padScript = null;
                _input.SyntheticPad = null;
                return "pad script stopped";
            case "binds":
                return string.Join("  ", PadActions.All.Select(a =>
                    $"{a}={PadGlyphs.Name(_padConfig.Bindings.Primary(a), PromptGlyphs.Style)}"));
            case "bind" when args.Length >= 3 && Enum.TryParse<PadAction>(args[1], true, out var action):
            {
                var mask = PadButton.None;
                foreach (var name in args[2..].SelectMany(a => a.Split('+', ',')))
                {
                    if (string.Equals(name, "none", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!PadButtons.TryParse(name, out var b))
                        return $"unknown button '{name}'";
                    mask |= b;
                }

                _padConfig.Bindings.Set(action, mask);
                _padConfig.Save(_padUserPath);
                return $"{action} -> {mask} (saved to saves/gamepad.json)";
            }
            case "reset":
                if (File.Exists(_padUserPath))
                    File.Delete(_padUserPath);
                ReloadPadConfig();
                return "gamepad bindings reset to content defaults";
            case "rumble" when args.Length >= 2:
                _padConfig.Tuning.Rumble = args[1] is "on" or "1" or "true";
                _padConfig.Save(_padUserPath);
                if (_padConfig.Tuning.Rumble)
                    _pad.Rumble.Pulse(0.6f, 0.6f, 0.3f);
                return $"rumble {(_padConfig.Tuning.Rumble ? "on" : "off")}";
            case "assist" when args.Length >= 2:
                _padConfig.Tuning.AimAssist = args[1] is "on" or "1" or "true";
                _padConfig.Save(_padUserPath);
                return $"aim assist {(_padConfig.Tuning.AimAssist ? "on" : "off")}";
            default:
                return "pad status | pad run <steps> | pad stop | pad binds | pad bind <action> <buttons> | pad reset | pad rumble on|off | pad assist on|off";
        }
    }
}
