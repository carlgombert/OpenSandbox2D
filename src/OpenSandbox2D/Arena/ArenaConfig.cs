namespace OpenSandbox2D.Arena;

public enum ArenaModeKind
{
    TeamDeathmatch = 0,
    FreeForAll = 1,
    GunGame = 2,
    Flashlight = 3,
    Manhunt = 4,
    BattleRoyale = 5
}

public enum ArenaLightingPreset
{
    Day = 0,
    Dusk = 1,
    Night = 2,
    Flashlight = 3
}

public enum ArenaWeaponRule
{
    Standard = 0,
    PistolsOnly = 1,
    SnipersOnly = 2,
    ShotgunsOnly = 3,
    KnivesAndCrossbows = 4,
    RpgMayhem = 5
}

public enum BotDifficulty
{
    Recruit = 0,
    Regular = 1,
    Hardened = 2,
    Veteran = 3,
    Neural = 4
}

public enum ArenaTeam
{
    None = 0,
    Alpha = 1,
    Bravo = 2
}

/// <summary>
/// Full match configuration configured in the Arena Lobby and synchronized over LAN.
/// </summary>
public sealed record ArenaMatchConfig(
    ArenaModeKind Mode = ArenaModeKind.TeamDeathmatch,
    string MapId = "arena_pitch",
    int ScoreLimit = 25,
    int TimeLimitSeconds = 300,
    int BotCount = 5,
    BotDifficulty BotDifficulty = BotDifficulty.Regular,
    ArenaLightingPreset Lighting = ArenaLightingPreset.Night,
    ArenaWeaponRule WeaponRule = ArenaWeaponRule.Standard,
    bool Hardcore = false,
    bool HeadshotsOnly = false,
    bool KillstreaksEnabled = true,
    bool FriendlyFire = false,
    string ManhuntHunterKey = "",
    bool RoyaleRichLoot = false,
    int RoyaleStormPace = 1)
{
    public const int MinBots = 0;
    public const int MaxBots = 10;
    /// <summary>Battle Royale: up to 24 fighters, players and bots together.</summary>
    public const int MaxRoyaleBots = 23;
    public const int DefaultRoyaleBots = 15;
    public const int ModeCount = 6;
    public const int ManhuntRoundsToWin = 2;
    public const int ManhuntMaxRounds = 3;

    public bool IsTeamMode => Mode == ArenaModeKind.TeamDeathmatch;
    public bool IsManhunt => Mode == ArenaModeKind.Manhunt;
    public bool IsBattleRoyale => Mode == ArenaModeKind.BattleRoyale;
    public bool HasTeams => Mode is ArenaModeKind.TeamDeathmatch or ArenaModeKind.Manhunt;
    public bool IsFlashlight => !IsManhunt && !IsBattleRoyale && (Mode == ArenaModeKind.Flashlight || Lighting == ArenaLightingPreset.Flashlight);
    public bool UsesBlackoutDarkness => IsFlashlight || IsManhunt;
    public bool AllowsKillstreaks => KillstreaksEnabled && Mode is not (ArenaModeKind.GunGame or ArenaModeKind.Manhunt or ArenaModeKind.BattleRoyale);
    public int BaseMaxHealth => Hardcore ? 45 : 100;
    public float DamageScale => Hardcore ? 1.55f : 1f;
    /// <summary>The corner radar of the small arenas (Battle Royale draws its own minimap).</summary>
    public bool ShowRadar => !Hardcore && !UsesBlackoutDarkness && !IsBattleRoyale;
    public int MaxBotsForMode => IsBattleRoyale ? MaxRoyaleBots : MaxBots;

    public static string StormPaceName(int pace) => pace switch
    {
        0 => "Short",
        2 => "Long",
        _ => "Standard"
    };

    /// <summary>Battle Royale is played only on its own maps, and the other modes only on the arenas.</summary>
    public static bool MapFitsMode(ArenaMapDef map, ArenaModeKind mode) =>
        mode == ArenaModeKind.BattleRoyale ? map.Royale is not null : map.Royale is null;

    public ArenaMatchConfig Sanitize(IReadOnlyList<ArenaMapDef> maps)
    {
        var fitting = maps.Where(m => MapFitsMode(m, Mode)).ToList();
        if (fitting.Count == 0)
            fitting = maps.ToList();
        string mapId = fitting.Any(m => string.Equals(m.Id, MapId, StringComparison.OrdinalIgnoreCase))
            ? MapId
            : fitting.Count > 0 ? fitting[0].Id : "arena_pitch";
        int score = Mode switch
        {
            ArenaModeKind.GunGame => 18,
            ArenaModeKind.Manhunt => ManhuntRoundsToWin,
            ArenaModeKind.FreeForAll or ArenaModeKind.Flashlight => Math.Clamp(ScoreLimit, 5, 50),
            _ => Math.Clamp(ScoreLimit, 10, 100)
        };
        int time = Math.Clamp(TimeLimitSeconds, 60, 900);
        int bots = Math.Clamp(BotCount, MinBots, MaxBotsForMode);
        return this with
        {
            MapId = mapId,
            ScoreLimit = score,
            TimeLimitSeconds = time,
            BotCount = bots,
            ManhuntHunterKey = ManhuntHunterKey ?? "",
            RoyaleStormPace = Math.Clamp(RoyaleStormPace, 0, 2)
        };
    }

    /// <summary>
    /// Resolves the effective primary and secondary weapon ids under the current <see cref="WeaponRule"/>.
    /// In Gun Game, the ladder overrides loadouts completely.
    /// </summary>
    public (string Primary, string Secondary) ResolveWeapons(LoadoutDef loadout) => WeaponRule switch
    {
        ArenaWeaponRule.PistolsOnly => ("stechkin", "pistol"),
        ArenaWeaponRule.SnipersOnly => ("bolt_sniper", "sniper"),
        ArenaWeaponRule.ShotgunsOnly => ("auto_shotgun", "shotgun"),
        ArenaWeaponRule.KnivesAndCrossbows => ("crossbow", "ballistic_knife"),
        ArenaWeaponRule.RpgMayhem => ("rpg", "combat_knife"),
        _ => (loadout.PrimaryWeaponId, loadout.SecondaryWeaponId)
    };

    public static string ModeName(ArenaModeKind mode) => mode switch
    {
        ArenaModeKind.TeamDeathmatch => "Team Deathmatch",
        ArenaModeKind.FreeForAll => "Free-For-All",
        ArenaModeKind.GunGame => "Gun Game",
        ArenaModeKind.Flashlight => "Flashlight",
        ArenaModeKind.Manhunt => "Manhunt",
        ArenaModeKind.BattleRoyale => "Battle Royale",
        _ => mode.ToString()
    };

    public static string ModeShort(ArenaModeKind mode) => mode switch
    {
        ArenaModeKind.TeamDeathmatch => "TDM",
        ArenaModeKind.FreeForAll => "FFA",
        ArenaModeKind.GunGame => "GUN GAME",
        ArenaModeKind.Flashlight => "FLASHLIGHT",
        ArenaModeKind.Manhunt => "MANHUNT",
        ArenaModeKind.BattleRoyale => "ROYALE",
        _ => mode.ToString()
    };

    public static string LightingName(ArenaLightingPreset preset) => preset switch
    {
        ArenaLightingPreset.Day => "Daylight",
        ArenaLightingPreset.Dusk => "Dusk",
        ArenaLightingPreset.Night => "Night Floodlights",
        ArenaLightingPreset.Flashlight => "Flashlight",
        _ => preset.ToString()
    };

    public static string WeaponRuleName(ArenaWeaponRule rule) => rule switch
    {
        ArenaWeaponRule.Standard => "Standard Loadouts",
        ArenaWeaponRule.PistolsOnly => "Pistols Only",
        ArenaWeaponRule.SnipersOnly => "Snipers Only",
        ArenaWeaponRule.ShotgunsOnly => "Shotguns Only",
        ArenaWeaponRule.KnivesAndCrossbows => "Crossbows & Knives",
        ArenaWeaponRule.RpgMayhem => "RPG Mayhem",
        _ => rule.ToString()
    };

    /// <summary>Map hour used to drive <c>TimeOfDayLighting</c> for each Arena stadium lighting preset.</summary>
    public static float LightingHour(ArenaLightingPreset preset) => preset switch
    {
        ArenaLightingPreset.Day => 13.0f,
        ArenaLightingPreset.Dusk => 19.2f,
        ArenaLightingPreset.Night => 23.0f,
        ArenaLightingPreset.Flashlight => 0.0f,
        _ => 13.0f
    };
}
