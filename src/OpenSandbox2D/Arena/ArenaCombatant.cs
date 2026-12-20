using OpenSandbox2D.Looks;

namespace OpenSandbox2D.Arena;

/// <summary>
/// Per-combatant runtime state inside an Arena match (shared uniformly by human players and AI bots).
/// </summary>
public sealed class ArenaCombatant
{
    public string Key { get; }
    public int SimId { get; }
    public string? BotId { get; }
    public string Name { get; set; }
    public bool IsBot => BotId is not null;
    public ArenaTeam Team { get; set; }
    public LoadoutDef Loadout { get; set; }
    public PlayerAppearance? Look { get; set; }
    /// <summary>True for the single Hunter ("Piggy") in Manhunt mode.</summary>
    public bool IsManhuntHunter { get; set; }
    /// <summary>Optional fixed character sprite id (e.g. "piggy") overriding composed player/bot looks.</summary>
    public string? SpriteOverride { get; set; }

    // Scoreboard counters
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Assists { get; set; }
    public int Headshots { get; set; }
    public int MeleeKills { get; set; }
    public int ExplosiveKills { get; set; }
    public int CurrentStreak { get; set; }
    public int BestStreak { get; set; }
    public int GunGameTier { get; set; }

    // Combatant live vitality / timers
    public bool Alive { get; set; } = true;
    /// <summary>A LAN player who left the battleground mid-match: out for good (no respawn, no Manhunt head count).</summary>
    public bool Departed { get; set; }
    public int Health { get; set; } = 100;
    public int MaxHealth { get; set; } = 100;
    public int ArmorHp { get; set; }
    public int MaxArmorHp { get; set; } = 100;
    public float TimeSinceDamaged { get; set; } = 99f;
    public float RegenCarry { get; set; }

    /// <summary>World body vitals at the last sync (see <see cref="ArenaVitalsSync"/>).</summary>
    public int SyncedHealth { get; set; } = 100;
    public int SyncedArmor { get; set; }
    public float RespawnTimer { get; set; }
    public float SpawnProtection { get; set; }
    public bool ActivePrimary { get; set; } = true;

    // Last damage / killer tracking (for Assists, Revenge medal, and Killer Camera Pan)
    public string? LastDamagedByKey { get; set; }
    public float LastDamagedByTime { get; set; }
    public string? LastKillerKey { get; set; }
    public float KillerCamX { get; set; }
    public float KillerCamY { get; set; }
    public string KillerCamName { get; set; } = "";
    public string KillerCamWeapon { get; set; } = "";
    /// <summary>The killer's health, armour or shield and max health when they got the kill (-1 = no killer).</summary>
    public int KillerHealthAtKill { get; set; } = -1;
    public int KillerArmorAtKill { get; set; } = -1;
    public int KillerMaxHealthAtKill { get; set; } = -1;

    /// <summary>Battle Royale kit (inventory, loot state, placement); null in other modes.</summary>
    public RoyaleKit? Royale { get; set; }

    // Killstreak flags (reset on death? In COD, earned streaks persist until used, while streak counter resets on death!)
    public bool UavReady { get; set; }
    public bool FlakReady { get; set; }
    public bool MortarReady { get; set; }

    // Recent multi-kill tracking
    public int RapidKillCount { get; set; }
    public float RapidKillWindow { get; set; }

    // World position snapshot (updated every tick for radar, spawn picker, and bot AI)
    public float X { get; set; }
    public float Y { get; set; }
    /// <summary>Current aim direction in radians (used by Flashlight mode cone vision).</summary>
    public float AimAngle { get; set; }

    // Visible body state of a human player, copied from the world body every tick (what another player can read
    // off the sprite). Bots read other bots' bodies directly.
    /// <summary>Movement speed multiplier from leg wounds or lost legs (1 = unhurt).</summary>
    public float BodySpeedScale { get; set; } = 1f;
    public bool OneArmed { get; set; }
    public bool Disarmed { get; set; }
    public bool Bleeding { get; set; }

    /// <summary>Kills this combatant has scored on each victim this match, by victim key (the scoreboard's head-to-head).</summary>
    public Dictionary<string, int> KillsByVictim { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int KillsOn(string victimKey) => KillsByVictim.TryGetValue(victimKey, out int n) ? n : 0;

    /// <summary>Copies the visible state of a world body (pure C#: <see cref="Combat.BodyDamageState"/>).</summary>
    public void SyncBody(Combat.BodyDamageState body)
    {
        BodySpeedScale = body.MoveSpeedScale;
        OneArmed = body.IsOneArmed;
        Disarmed = body.IsDisarmed;
        Bleeding = body.IsBleeding;
    }

    public ArenaCombatant(string key, int simId, string? botId, string name, ArenaTeam team, LoadoutDef loadout)
    {
        Key = key;
        SimId = simId;
        BotId = botId;
        Name = name;
        Team = team;
        Loadout = loadout;
    }

    public static string PlayerKey(int simId) => $"p:{simId}";
    public static string BotKey(string botId) => $"b:{botId}";

    public float KdRatio => Deaths == 0 ? Kills : (float)Kills / Deaths;

    /// <summary>Ready killstreaks packed for the LAN snapshot: 1 UAV, 2 Flak, 4 Mortar.</summary>
    public byte StreakFlags
    {
        get => (byte)((UavReady ? 1 : 0) | (FlakReady ? 2 : 0) | (MortarReady ? 4 : 0));
        set
        {
            UavReady = (value & 1) != 0;
            FlakReady = (value & 2) != 0;
            MortarReady = (value & 4) != 0;
        }
    }

    public ArenaPerkDef Perk => ArenaPerks.Get(Loadout.PerkId);

    public int AbsorbArmorDamage(int incoming)
    {
        if (incoming <= 0 || ArmorHp <= 0)
            return incoming;
        int absorbed = Math.Min(ArmorHp, incoming);
        ArmorHp -= absorbed;
        return incoming - absorbed;
    }

    /// <summary>Stores the killer's vitals for the death screen (null or self = none).</summary>
    public void SnapshotKiller(ArenaCombatant? killer)
    {
        if (killer is null || ReferenceEquals(killer, this))
        {
            KillerHealthAtKill = KillerArmorAtKill = KillerMaxHealthAtKill = -1;
            return;
        }
        KillerHealthAtKill = Math.Max(0, killer.Health);
        KillerArmorAtKill = Math.Max(0, killer.ArmorHp);
        KillerMaxHealthAtKill = Math.Max(1, killer.MaxHealth);
    }

    public void PrepareForSpawn(int baseMaxHealth, int? armorOverride = null, int? maxArmorOverride = null)
    {
        Alive = true;
        MaxHealth = baseMaxHealth;
        Health = baseMaxHealth;
        ArmorHp = armorOverride ?? Perk.StartingArmor;
        MaxArmorHp = maxArmorOverride ?? Math.Max(60, ArmorHp);
        TimeSinceDamaged = 99f;
        RegenCarry = 0f;
        SyncedHealth = Health;
        SyncedArmor = ArmorHp;
        RespawnTimer = 0f;
        SpawnProtection = 2.0f;
        ActivePrimary = true;
    }
}
