namespace FreeTown.Arena;

public enum ArenaModeKind
{
    TeamDeathmatch = 0,
    FreeForAll = 1,
    GunGame = 2
}

public enum ArenaLightingPreset
{
    Day = 0,
    Dusk = 1,
    Night = 2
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
    Veteran = 3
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
    bool FriendlyFire = false)
{
    public const int MinBots = 0;
    public const int MaxBots = 10;

    public bool IsTeamMode => Mode == ArenaModeKind.TeamDeathmatch;
    public int BaseMaxHealth => Hardcore ? 45 : 100;
    public float DamageScale => Hardcore ? 1.55f : 1f;
    public bool ShowRadar => !Hardcore;

    public ArenaMatchConfig Sanitize(IReadOnlyList<ArenaMapDef> maps)
    {
        string mapId = maps.Any(m => string.Equals(m.Id, MapId, StringComparison.OrdinalIgnoreCase))
            ? MapId
            : maps.Count > 0 ? maps[0].Id : "arena_pitch";
        int score = Mode switch
        {
            ArenaModeKind.GunGame => 18,
            ArenaModeKind.FreeForAll => Math.Clamp(ScoreLimit, 5, 50),
            _ => Math.Clamp(ScoreLimit, 10, 100)
        };
        int time = Math.Clamp(TimeLimitSeconds, 120, 900);
        int bots = Math.Clamp(BotCount, MinBots, MaxBots);
        return this with
        {
            MapId = mapId,
            ScoreLimit = score,
            TimeLimitSeconds = time,
            BotCount = bots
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
        _ => mode.ToString()
    };

    public static string ModeShort(ArenaModeKind mode) => mode switch
    {
        ArenaModeKind.TeamDeathmatch => "TDM",
        ArenaModeKind.FreeForAll => "FFA",
        ArenaModeKind.GunGame => "GUN GAME",
        _ => mode.ToString()
    };

    public static string LightingName(ArenaLightingPreset preset) => preset switch
    {
        ArenaLightingPreset.Day => "Daylight",
        ArenaLightingPreset.Dusk => "Dusk",
        ArenaLightingPreset.Night => "Night Floodlights",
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
        _ => 13.0f
    };
}
