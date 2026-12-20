using OpenSandbox2D.Arena;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Ui.Arena;

public enum ArenaLobbyEventKind
{
    None,
    ConfigChanged,
    TeamToggled,
    ReadyToggled,
    OpenLoadout,
    StartMatch,
    Closed
}

public readonly record struct ArenaLobbyEvent(ArenaLobbyEventKind Kind, ArenaMatchConfig? NewConfig = null);

/// <summary>
/// Redesigned 480x270 Arena Pre-Match Lobby UI with clean 2-column briefing layout:
/// - Left column: Hero Map Thumbnail Card + 2x3 spaced settings grid + Weapon Rules + 4 Modifier pills
/// - Right column: Walk-in Squad Roster + Team/Loadouts/Ready/Leave + full-width Start Match button
/// </summary>
public sealed class ArenaLobbyScreen
{
    private static readonly Rectangle Window = new(20, 12, 440, 246);
    private static readonly Rectangle MapCard = new(30, 34, 244, 56);
    private static readonly Rectangle MapThumbBox = new(34, 38, 78, 48);
    private static readonly Rectangle RosterBox = new(284, 34, 166, 148);

    private static readonly Rectangle BtnTeam = new(284, 188, 80, 16);
    private static readonly Rectangle BtnLoadout = new(370, 188, 80, 16);
    private static readonly Rectangle BtnReady = new(284, 209, 80, 16);
    private static readonly Rectangle BtnClose = new(370, 209, 80, 16);
    private static readonly Rectangle BtnStart = new(284, 231, 166, 17);

    private static readonly int[] ScoreChoices = { 10, 15, 20, 25, 30, 40, 50 };
    private static readonly int[] TimeChoices = { 120, 180, 300, 420, 600 };

    private readonly UiPainter _paint;
    private readonly ArenaCatalog _catalog;
    private readonly Func<string, TileMap?> _lookupMap;
    private readonly Dictionary<string, Texture2D> _thumbs = new(StringComparer.OrdinalIgnoreCase);

    private string? _hover;

    public ArenaLobbyScreen(UiPainter paint, ArenaCatalog catalog, Func<string, TileMap?> lookupMap)
    {
        _paint = paint;
        _catalog = catalog;
        _lookupMap = lookupMap;
    }

    public bool IsOpen { get; private set; }

    public void Open()
    {
        IsOpen = true;
        _hover = null;
    }

    public void Close() => IsOpen = false;

    public ArenaLobbyEvent Handle(in UiInput ui, ArenaLobbyState lobby, int localSimId, bool canEditConfig)
    {
        if (!IsOpen) return default;

        if (ui.Cancel)
        {
            Close();
            return new ArenaLobbyEvent(ArenaLobbyEventKind.Closed);
        }

        _hover = HitTest(ui, canEditConfig, lobby.Config.IsTeamMode);
        if (!ui.Click || _hover is null)
            return default;

        switch (_hover)
        {
            case "close":
                Close();
                return new ArenaLobbyEvent(ArenaLobbyEventKind.Closed);
            case "loadout":
                return new ArenaLobbyEvent(ArenaLobbyEventKind.OpenLoadout);
            case "team":
                return new ArenaLobbyEvent(ArenaLobbyEventKind.TeamToggled);
            case "ready":
                return new ArenaLobbyEvent(ArenaLobbyEventKind.ReadyToggled);
            case "start":
                if (canEditConfig && lobby.CanStart)
                    return new ArenaLobbyEvent(ArenaLobbyEventKind.StartMatch);
                return default;
        }

        if (!canEditConfig)
            return default;

        var cfg = lobby.Config;
        if (_hover == "mod:hc") return new ArenaLobbyEvent(ArenaLobbyEventKind.ConfigChanged, cfg with { Hardcore = !cfg.Hardcore });
        if (_hover == "mod:hs") return new ArenaLobbyEvent(ArenaLobbyEventKind.ConfigChanged, cfg with { HeadshotsOnly = !cfg.HeadshotsOnly });
        if (_hover == "mod:ks") return new ArenaLobbyEvent(ArenaLobbyEventKind.ConfigChanged, cfg with { KillstreaksEnabled = !cfg.KillstreaksEnabled });
        if (_hover == "mod:ff") return new ArenaLobbyEvent(ArenaLobbyEventKind.ConfigChanged, cfg with { FriendlyFire = !cfg.FriendlyFire });

        var parts = _hover.Split(':');
        if (parts.Length == 2 && int.TryParse(parts[1], out int cell))
        {
            int dir = parts[0] == "prev" ? -1 : 1;
            var updated = StepSetting(cfg, lobby, cell, dir);
            if (updated != cfg)
                return new ArenaLobbyEvent(ArenaLobbyEventKind.ConfigChanged, updated.Sanitize(_catalog.Maps));
        }

        return default;
    }

    // Setting ids: 0=Map, 1=Mode, 2=Lighting, 3=ScoreLimit, 4=TimeLimit, 5=BotCount, 6=BotDifficulty, 7=WeaponRule/Hunter
    private ArenaMatchConfig StepSetting(ArenaMatchConfig cfg, ArenaLobbyState lobby, int id, int dir)
    {
        switch (id)
        {
            case 0: // Map
            {
                var maps = _catalog.Maps.Where(m => ArenaMatchConfig.MapFitsMode(m, cfg.Mode)).ToList();
                if (maps.Count == 0) return cfg;
                int idx = 0;
                for (int i = 0; i < maps.Count; i++)
                    if (string.Equals(maps[i].Id, cfg.MapId, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
                return cfg with { MapId = maps[(idx + dir + maps.Count) % maps.Count].Id };
            }
            case 1: // Mode
            {
                var nextMode = (ArenaModeKind)(((int)cfg.Mode + dir + ArenaMatchConfig.ModeCount) % ArenaMatchConfig.ModeCount);
                int nextTime = cfg.TimeLimitSeconds;
                if (nextMode == ArenaModeKind.BattleRoyale && cfg.Mode != ArenaModeKind.BattleRoyale)
                    return cfg with { Mode = nextMode, BotCount = Math.Max(cfg.BotCount, ArenaMatchConfig.DefaultRoyaleBots), Lighting = ArenaLightingPreset.Day };
                if (cfg.Mode == ArenaModeKind.BattleRoyale && nextMode != ArenaModeKind.BattleRoyale)
                    return cfg with { Mode = nextMode, BotCount = Math.Min(cfg.BotCount, ArenaMatchConfig.MaxBots) };
                if (nextMode == ArenaModeKind.Manhunt && cfg.Mode != ArenaModeKind.Manhunt)
                    nextTime = 120;
                else if (cfg.Mode == ArenaModeKind.Manhunt && nextMode != ArenaModeKind.Manhunt && cfg.TimeLimitSeconds == 120)
                    nextTime = 300;
                return cfg with { Mode = nextMode, TimeLimitSeconds = nextTime };
            }
            case 2: // Lighting
                if (cfg.Mode is ArenaModeKind.Flashlight or ArenaModeKind.Manhunt) return cfg;
                return cfg with { Lighting = (ArenaLightingPreset)(((int)cfg.Lighting + dir + 4) % 4) };
            case 3: // Score Limit (Battle Royale: storm pace)
            {
                if (cfg.IsBattleRoyale)
                    return cfg with { RoyaleStormPace = (cfg.RoyaleStormPace + dir + 3) % 3 };
                if (cfg.Mode is ArenaModeKind.GunGame or ArenaModeKind.Manhunt) return cfg;
                int idx = Array.IndexOf(ScoreChoices, cfg.ScoreLimit);
                if (idx < 0) idx = 3;
                return cfg with { ScoreLimit = ScoreChoices[(idx + dir + ScoreChoices.Length) % ScoreChoices.Length] };
            }
            case 4: // Time Limit (Battle Royale: loot)
            {
                if (cfg.IsBattleRoyale)
                    return cfg with { RoyaleRichLoot = !cfg.RoyaleRichLoot };
                int idx = Array.IndexOf(TimeChoices, cfg.TimeLimitSeconds);
                if (idx < 0) idx = 1;
                return cfg with { TimeLimitSeconds = TimeChoices[(idx + dir + TimeChoices.Length) % TimeChoices.Length] };
            }
            case 5: // Bot Count
                return cfg with { BotCount = Math.Clamp(cfg.BotCount + dir, ArenaMatchConfig.MinBots, cfg.MaxBotsForMode) };
            case 6: // Bot Difficulty
                return cfg with { BotDifficulty = (BotDifficulty)(((int)cfg.BotDifficulty + dir + 5) % 5) };
            case 7: // Weapon Rules (or Manhunt Hunter selector; Battle Royale has loot only)
            {
                if (cfg.IsBattleRoyale) return cfg;
                if (cfg.Mode == ArenaModeKind.Manhunt)
                {
                    var choices = BuildHunterChoices(cfg, lobby);
                    int idx = 0;
                    for (int i = 0; i < choices.Count; i++)
                    {
                        if (string.Equals(choices[i], cfg.ManhuntHunterKey, StringComparison.OrdinalIgnoreCase))
                        {
                            idx = i;
                            break;
                        }
                    }
                    return cfg with { ManhuntHunterKey = choices[(idx + dir + choices.Count) % choices.Count] };
                }
                return cfg with { WeaponRule = (ArenaWeaponRule)(((int)cfg.WeaponRule + dir + 6) % 6) };
            }
            default:
                return cfg;
        }
    }

    private static List<string> BuildHunterChoices(ArenaMatchConfig cfg, ArenaLobbyState lobby)
    {
        var list = new List<string> { "" }; // Random (Any)
        foreach (var m in lobby.Members)
            list.Add(ArenaCombatant.PlayerKey(m.SimId));
        if (cfg.BotCount > 0)
            list.Add("bot");
        return list;
    }

    private static string FormatHunterChoice(ArenaMatchConfig cfg, ArenaLobbyState lobby, int localSimId)
    {
        string key = cfg.ManhuntHunterKey?.Trim() ?? "";
        if (string.IsNullOrEmpty(key) || string.Equals(key, "random", StringComparison.OrdinalIgnoreCase))
            return "Random (Any)";
        if (string.Equals(key, "bot", StringComparison.OrdinalIgnoreCase))
            return cfg.BotCount > 0 ? "AI Bot (Piggy)" : "Random (Any)";
        foreach (var m in lobby.Members)
        {
            if (string.Equals(ArenaCombatant.PlayerKey(m.SimId), key, StringComparison.OrdinalIgnoreCase))
                return m.SimId == localSimId ? $"{m.Name} (You)" : m.Name;
        }
        return "Random (Any)";
    }

    // ------------------------------------------------------------------ layout geometry

    private static Rectangle CellBounds(int id) => id switch
    {
        0 => new Rectangle(118, 40, 150, 16), // Map selector inside Hero Map Card
        1 => new Rectangle(30, 105, 118, 16), // Mode
        2 => new Rectangle(156, 105, 118, 16),// Lighting
        3 => new Rectangle(30, 134, 118, 16), // Score
        4 => new Rectangle(156, 134, 118, 16),// Time
        5 => new Rectangle(30, 163, 118, 16), // Bots
        6 => new Rectangle(156, 163, 118, 16),// Skill
        _ => new Rectangle(30, 193, 244, 16)  // Weapon Rules (full width)
    };

    private static Rectangle CellPrev(int id) { var b = CellBounds(id); return new Rectangle(b.X, b.Y, 14, b.Height); }
    private static Rectangle CellNext(int id) { var b = CellBounds(id); return new Rectangle(b.Right - 14, b.Y, 14, b.Height); }
    private static Rectangle CellField(int id) { var b = CellBounds(id); return new Rectangle(b.X + 16, b.Y, b.Width - 32, b.Height); }

    private static Rectangle ModPill(int idx) => new(30 + idx * 62, 231, 58, 17);

    private string? HitTest(in UiInput ui, bool canEdit, bool isTeamMode)
    {
        if (!ui.Active) return null;
        if (ui.Over(BtnClose)) return "close";
        if (ui.Over(BtnLoadout)) return "loadout";
        if (isTeamMode && ui.Over(BtnTeam)) return "team";
        if (ui.Over(BtnReady)) return "ready";
        if (canEdit && ui.Over(BtnStart)) return "start";

        if (!canEdit) return null;

        for (int id = 0; id < 8; id++)
        {
            if (ui.Over(CellPrev(id))) return $"prev:{id}";
            if (ui.Over(CellNext(id))) return $"next:{id}";
            if (ui.Over(CellField(id))) return $"next:{id}";
        }

        if (ui.Over(ModPill(0))) return "mod:hc";
        if (ui.Over(ModPill(1))) return "mod:hs";
        if (ui.Over(ModPill(2))) return "mod:ks";
        if (ui.Over(ModPill(3))) return "mod:ff";
        return null;
    }

    private Texture2D? EnsureMapThumb(GraphicsDevice gd, string mapId)
    {
        if (_thumbs.TryGetValue(mapId, out var tex))
            return tex;
        var map = _lookupMap(mapId);
        if (map is null) return null;
        var baked = ArenaRadarView.BuildMapTexture(gd, map);
        _thumbs[mapId] = baked;
        return baked;
    }

    // ------------------------------------------------------------------ pixel pass

    public void DrawPixels(SpriteBatch sb, ArenaLobbyState lobby, int localSimId, bool canEditConfig)
    {
        if (!IsOpen) return;

        _paint.Rect(sb, 0, 0, HudLayout.W, HudLayout.H, Palette.Black * 0.62f);
        _paint.Panel(sb, Window);
        _paint.Header(sb, Window);

        // Hero Map Card + Thumbnail
        _paint.Rect(sb, MapCard, Palette.Named("night"));
        _paint.Outline(sb, MapCard, Palette.Named("coal"));
        var thumb = EnsureMapThumb(sb.GraphicsDevice, lobby.Config.MapId);
        if (thumb is not null)
            sb.Draw(thumb, UiPainter.Inset(MapThumbBox, 1), Color.White);
        _paint.Outline(sb, MapThumbBox, Palette.Gold);

        // Settings selectors (id 0..7)
        for (int id = 0; id < 8; id++)
        {
            if (canEditConfig)
            {
                _paint.ArrowButton(sb, CellPrev(id), true, true, _hover == $"prev:{id}");
                _paint.ArrowButton(sb, CellNext(id), false, true, _hover == $"next:{id}");
            }
            var look = canEditConfig && _hover == $"next:{id}" ? SlotLook.Hover : SlotLook.Normal;
            _paint.SlotBox(sb, CellField(id), look);
        }

        // 4 Modifier toggle pills across bottom left
        var cfg = lobby.Config;
        bool[] mods = { cfg.Hardcore, cfg.HeadshotsOnly, cfg.AllowsKillstreaks, cfg.FriendlyFire };
        string[] modKeys = { "mod:hc", "mod:hs", "mod:ks", "mod:ff" };
        for (int i = 0; i < 4; i++)
        {
            var r = ModPill(i);
            var look = mods[i] ? SlotLook.Selected : (_hover == modKeys[i] && canEditConfig ? SlotLook.Hover : SlotLook.Normal);
            _paint.SlotBox(sb, r, look);
            if (mods[i])
                _paint.Rect(sb, r.X + 2, r.Y + 1, r.Width - 4, 2, Palette.Gold);
        }

        // Right column: Roster panel
        _paint.Rect(sb, RosterBox, Palette.Named("night"));
        _paint.Outline(sb, RosterBox, Palette.Named("coal"));
        _paint.Rect(sb, RosterBox.X + 1, RosterBox.Y + 1, RosterBox.Width - 2, 14, Palette.Named("graphite"));

        int ry = RosterBox.Y + 19;
        foreach (var m in lobby.Members)
        {
            if (ry + 20 > RosterBox.Bottom - 20) break;
            Color teamCol;
            if (cfg.IsManhunt)
            {
                string pKey = ArenaCombatant.PlayerKey(m.SimId);
                teamCol = string.Equals(cfg.ManhuntHunterKey, pKey, StringComparison.OrdinalIgnoreCase)
                    ? Palette.Named("signalred")
                    : string.IsNullOrWhiteSpace(cfg.ManhuntHunterKey) ? Palette.Gold : Palette.Named("sky");
            }
            else
            {
                teamCol = !cfg.IsTeamMode ? Palette.Gold
                    : m.Team == ArenaTeam.Bravo ? Palette.Named("coral") : Palette.Named("sky");
            }
            _paint.Rect(sb, RosterBox.X + 4, ry, RosterBox.Width - 8, 18, Palette.Named("graphite"));
            _paint.Rect(sb, RosterBox.X + 4, ry, 3, 18, teamCol);
            if (m.Ready)
                _paint.Rect(sb, RosterBox.Right - 13, ry + 6, 5, 5, Palette.Named("olive"));
            ry += 21;
        }
        _paint.Rect(sb, RosterBox.X + 4, RosterBox.Bottom - 17, RosterBox.Width - 8, 1, Palette.Named("coal"));

        // Action buttons
        _paint.Button(sb, BtnTeam, cfg.IsTeamMode, _hover == "team");
        _paint.Button(sb, BtnLoadout, true, _hover == "loadout");
        var local = lobby.Find(localSimId);
        _paint.Button(sb, BtnReady, true, _hover == "ready" || (local?.Ready == true));
        _paint.Button(sb, BtnClose, true, _hover == "close");
        _paint.Button(sb, BtnStart, canEditConfig && lobby.CanStart, _hover == "start");
    }

    // ------------------------------------------------------------------ text pass

    public void DrawText(in UiText t, ArenaLobbyState lobby, int localSimId, bool canEditConfig)
    {
        if (!IsOpen) return;

        var header = new Rectangle(Window.X + 3, Window.Y + 3, Window.Width - 6, 13);
        t.Draw("MALAYA SPORTIVNAYA ARENA  ·  MATCH LOBBY", header.X + 10, header.Y + 2.5f, 8f, Palette.Gold);
        t.Draw(canEditConfig ? "HOST" : "GUEST", header.Right - 10, header.Y + 2.5f, 7f, Palette.Named("fog"), TextAlign.Right);

        var cfg = lobby.Config;
        var mapDef = _catalog.GetMap(cfg.MapId);
        var tan = Palette.Named("tan");
        var fog = Palette.Named("fog");

        // Map Hero Card text
        var mf = CellField(0);
        t.Draw(mapDef.NameEn, mf.Center.X, mf.Y + 3.5f, HudLayout.Body, Palette.Gold, TextAlign.Center);
        var descLines = t.Wrap(mapDef.DescriptionEn, HudLayout.Tiny, 148f);
        for (int i = 0; i < Math.Min(2, descLines.Count); i++)
            t.Draw(descLines[i], 118, 60 + i * 8, HudLayout.Tiny, fog);
        t.Draw($"{mapDef.RecommendedPlayers} players", 268, 78, HudLayout.Tiny, tan, TextAlign.Right);

        // 2x3 Settings Grid + Weapon Rules (or Hunter Selector in Manhunt)
        string[] labels =
        {
            "", "GAME MODE", "LIGHTING",
            cfg.IsBattleRoyale ? "STORM PACE" : "SCORE LIMIT",
            cfg.IsBattleRoyale ? "LOOT" : "TIME LIMIT",
            "BOT FIGHTERS", "BOT SKILL",
            cfg.IsManhunt ? "HUNTER (PIGGY)" : "WEAPON RULES"
        };
        string[] values =
        {
            "",
            ArenaMatchConfig.ModeShort(cfg.Mode),
            cfg.IsManhunt ? "Night / Cone"
                : cfg.IsFlashlight ? "Flashlight"
                : cfg.Lighting == ArenaLightingPreset.Night ? "Night Lights"
                : ArenaMatchConfig.LightingName(cfg.Lighting),
            cfg.IsBattleRoyale ? ArenaMatchConfig.StormPaceName(cfg.RoyaleStormPace)
                : cfg.IsManhunt ? "Best of 3"
                : cfg.Mode == ArenaModeKind.GunGame ? $"{_catalog.GunGameLadder.Count} Tiers"
                : $"{cfg.ScoreLimit} Kills",
            cfg.IsBattleRoyale ? (cfg.RoyaleRichLoot ? "Rich" : "Standard")
                : cfg.IsManhunt ? $"{cfg.TimeLimitSeconds / 60}m / rnd" : $"{cfg.TimeLimitSeconds / 60} min",
            cfg.BotCount == 0 ? "None" : $"{cfg.BotCount} Bots",
            cfg.BotDifficulty.ToString(),
            cfg.IsBattleRoyale ? "Loot from chests"
                : cfg.IsManhunt ? FormatHunterChoice(cfg, lobby, localSimId)
                : cfg.Mode == ArenaModeKind.GunGame ? "Gun Game 18-Tier Ladder"
                : ArenaMatchConfig.WeaponRuleName(cfg.WeaponRule)
        };

        for (int id = 1; id < 8; id++)
        {
            var b = CellBounds(id);
            var f = CellField(id);
            t.Draw(labels[id], b.X, b.Y - 8, HudLayout.Tiny, id == 7 && cfg.IsManhunt ? Palette.Named("coral") : tan);
            Color valCol = id == 7 && cfg.IsManhunt ? Palette.Gold : Palette.Paper;
            t.Draw(values[id], f.Center.X, f.Y + 4f, HudLayout.Small, valCol, TextAlign.Center);
        }

        // Modifiers label + 4 pills
        t.Draw("MATCH MODIFIERS", 30, 222, HudLayout.Tiny, tan);
        string[] modNames = { "Hardcore", "Headshots", "Streaks", "Friendly Fire" };
        bool[] mods = { cfg.Hardcore, cfg.HeadshotsOnly, cfg.AllowsKillstreaks, cfg.FriendlyFire };
        for (int i = 0; i < 4; i++)
        {
            var r = ModPill(i);
            t.Draw(modNames[i], r.Center.X, r.Y + 5f, HudLayout.Tiny, mods[i] ? Palette.Gold : fog, TextAlign.Center);
        }

        // Roster Panel text
        int totalFighters = lobby.Members.Count + cfg.BotCount;
        t.Draw($"ROSTER ({totalFighters})", RosterBox.X + 6, RosterBox.Y + 4, HudLayout.Tiny, Palette.Gold);
        string rosterHeader = cfg.IsBattleRoyale ? "LAST ONE STANDING" : cfg.IsManhunt ? "1 PIGGY vs HUNTED" : cfg.IsTeamMode ? "ALPHA / BRAVO" : "FREE-FOR-ALL";
        t.Draw(rosterHeader, RosterBox.Right - 6, RosterBox.Y + 4, HudLayout.Tiny, cfg.IsManhunt ? Palette.Named("coral") : tan, TextAlign.Right);

        int ry = RosterBox.Y + 19;
        foreach (var m in lobby.Members)
        {
            if (ry + 20 > RosterBox.Bottom - 20) break;
            string nameTag = m.SimId == localSimId ? $"{m.Name} (You)" : m.Name;
            t.Draw(nameTag, RosterBox.X + 11, ry + 2.5f, HudLayout.Small, Palette.Paper);
            string sub;
            Color subCol = fog;
            if (cfg.IsManhunt)
            {
                string pKey = ArenaCombatant.PlayerKey(m.SimId);
                if (string.Equals(cfg.ManhuntHunterKey, pKey, StringComparison.OrdinalIgnoreCase))
                {
                    sub = "HUNTER · PIGGY (KNIFE)";
                    subCol = Palette.Named("coral");
                }
                else if (string.IsNullOrWhiteSpace(cfg.ManhuntHunterKey))
                {
                    sub = "RANDOM ROLE";
                }
                else
                {
                    sub = "HUNTED · PISTOL + LIGHT";
                    subCol = Palette.Named("sky");
                }
            }
            else
            {
                sub = m.Loadout.Name.Length > 14 ? m.Loadout.Name[..14] : m.Loadout.Name;
            }
            t.Draw(sub, RosterBox.X + 11, ry + 10.5f, HudLayout.Tiny, subCol);
            ry += 21;
        }

        string botSummary = cfg.BotCount == 0
            ? "No bots · add bots or LAN player"
            : cfg.IsManhunt && string.Equals(cfg.ManhuntHunterKey, "bot", StringComparison.OrdinalIgnoreCase)
                ? $"+ {cfg.BotCount} bots (1 Piggy, {Math.Max(0, cfg.BotCount - 1)} Hunted)"
                : $"+ {cfg.BotCount} {cfg.BotDifficulty} bots auto-balanced";
        t.Draw(botSummary, RosterBox.X + 6, RosterBox.Bottom - 12, HudLayout.Tiny, cfg.BotCount == 0 && !lobby.CanStart ? Palette.Named("coral") : fog);

        // Action buttons
        var local = lobby.Find(localSimId);
        string teamTxt = cfg.IsManhunt ? "Manhunt" : cfg.IsTeamMode ? $"Team: {local?.Team ?? ArenaTeam.Alpha}" : "Solo Mode";
        t.Draw(teamTxt, BtnTeam.Center.X, BtnTeam.Y + 4f, HudLayout.Small, cfg.IsTeamMode ? Palette.Paper : Palette.Named("ash"), TextAlign.Center);
        t.Draw("Loadouts", BtnLoadout.Center.X, BtnLoadout.Y + 4f, HudLayout.Small, Palette.Paper, TextAlign.Center);
        t.Draw(local?.Ready == true ? "Ready: ON" : "Ready Up", BtnReady.Center.X, BtnReady.Y + 4f, HudLayout.Small,
            local?.Ready == true ? Palette.Gold : Palette.Paper, TextAlign.Center);
        t.Draw("Leave", BtnClose.Center.X, BtnClose.Y + 4f, HudLayout.Small, Palette.Paper, TextAlign.Center);

        string startTxt = canEditConfig ? (lobby.CanStart ? "START MATCH" : "NEED 2+ FIGHTERS") : "WAITING FOR HOST";
        t.Draw(startTxt, BtnStart.Center.X, BtnStart.Y + 4.5f, HudLayout.Body,
            canEditConfig && lobby.CanStart ? Palette.Gold : Palette.Named("ash"), TextAlign.Center);
    }
}
