using OpenSandbox2D.Combat;
using OpenSandbox2D.Looks;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

public enum ArenaMatchPhase
{
    Warmup = 0,
    Playing = 1,
    PostMatch = 2,
    RoundEnd = 3
}

public sealed record KillFeedEntry(
    string KillerName,
    ArenaTeam KillerTeam,
    string VictimName,
    ArenaTeam VictimTeam,
    string WeaponName,
    bool Headshot,
    bool Melee,
    bool Explosive,
    bool Demoted,
    float Remaining);

public enum ArenaMatchEventKind
{
    CountdownTick,
    MatchStarted,
    CombatantKilled,
    CombatantRespawned,
    GunGameTierChanged,
    StreakEarned,
    StreakActivated,
    MortarImpact,
    RoundEnded,
    RoundStarted,
    MatchEnded
}

public sealed record ArenaMatchEvent(
    ArenaMatchEventKind Kind,
    string ActorKey = "",
    string TargetKey = "",
    string Detail = "",
    int Value = 0,
    float X = 0f,
    float Y = 0f);

/// <summary>
/// Host-authoritative Arena match state machine (pure C#, no MonoGame types).
/// Runs TDM, Free-For-All, and Gun Game with COD health regen, respawns, kill feed,
/// tactical radar, 3 killstreaks, arcade medals, post-match awards, and prize purse payouts.
/// </summary>
public sealed partial class ArenaMatchState
{
    public const float WarmupSeconds = 3.0f;
    public const float RespawnSeconds = 3.0f;
    public const float RoundEndSeconds = 3.2f;
    public const float PostMatchSeconds = 10.0f;
    public const float BaseRegenDelay = 3.8f;
    public const float BaseRegenRate = 24f;
    public const float KillFeedDuration = 5.5f;
    public const string ManhuntHunterName = "Piggy";
    public const string ManhuntHunterSpriteId = "piggy";
    public const string ManhuntHunterWeaponId = "combat_knife";
    public const string ManhuntHuntedWeaponId = "pistol";
    /// <summary>Every Arena bot's NPC id starts with this (arena_bot_1, arena_bot_2, ...).</summary>
    public const string BotIdPrefix = "arena_bot_";

    public static bool IsArenaBotId(string? npcId) =>
        npcId is not null && npcId.StartsWith(BotIdPrefix, StringComparison.OrdinalIgnoreCase);

    private readonly ArenaCatalog _catalog;
    private readonly IReadOnlyDictionary<string, Weapon> _weapons;
    private readonly LookCatalog? _looks;
    private readonly List<ArenaCombatant> _combatants = new();
    private readonly Dictionary<string, ArenaCombatant> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<KillFeedEntry> _killFeed = new();
    private readonly List<ArenaMatchEvent> _events = new();
    private readonly Random _rng;
    private int _lastCountdownNumber = 4;
    private readonly int _seed;

    public ArenaMatchConfig Config { get; }
    public ArenaMapDef MapDef { get; }
    public ArenaMatchPhase Phase { get; private set; } = ArenaMatchPhase.Warmup;
    public float PhaseTimer { get; private set; } = WarmupSeconds;
    public float TimeRemaining { get; private set; }
    /// <summary>Number of tiers on the Gun Game ladder (the Gun Game score limit).</summary>
    public int GunGameTierCount => _catalog.GunGameLadder.Count;
    public int AlphaScore { get; set; }
    public int BravoScore { get; set; }
    public int RoundNumber { get; set; } = 1;
    public string RoundHeadline { get; set; } = "";
    public string HunterKey { get; private set; } = "";
    public string WinnerHeadline { get; private set; } = "";
    public ArenaTeam WinningTeam { get; private set; } = ArenaTeam.None;
    public string WinningCombatantKey { get; private set; } = "";
    public IReadOnlyList<ArenaCalloutAward> PostMatchAwards { get; private set; } = Array.Empty<ArenaCalloutAward>();
    public ArenaPayoutResult LocalPayout { get; private set; } = ArenaPayoutResult.Zero;
    /// <summary>Set when the match ends: the local player (or their team) won.</summary>
    public bool LocalWon { get; private set; }
    /// <summary>Set when the match ends: the local player's place in the standings (1 = first); 0 when unknown.</summary>
    public int LocalRank { get; private set; }
    public bool LocalPayoutClaimed { get; set; }

    public int LocalViewerSimId { get; set; }
    public ArenaRadar Radar { get; } = new();
    public ArenaStreakSystem Streaks { get; }
    public ArenaMedalTracker Medals { get; } = new();

    public IReadOnlyList<ArenaCombatant> Combatants => _combatants;
    public IReadOnlyList<KillFeedEntry> KillFeed => _killFeed;
    public IReadOnlyList<ArenaMatchEvent> Events => _events;

    public ArenaCombatant? Hunter => Find(HunterKey);
    public bool IsHunter(ArenaCombatant? c) => Config.IsManhunt && c is not null && c.IsManhuntHunter;
    public bool IsHunterKey(string? key) => Config.IsManhunt && !string.IsNullOrWhiteSpace(key) && string.Equals(key, HunterKey, StringComparison.OrdinalIgnoreCase);
    public bool IsLocalViewerHunter => IsHunter(FindPlayer(LocalViewerSimId));
    public int AliveHuntedCount => _combatants.Count(c => c.Alive && !c.IsManhuntHunter);
    public int TotalHuntedCount => _combatants.Count(c => !c.IsManhuntHunter && !c.Departed);

    public static int ManhuntHunterMaxHealth(int huntedCount) =>
        Math.Clamp(180 + Math.Max(0, huntedCount - 1) * 35, 180, 360);

    public void RegisterManhuntHunter(string key)
    {
        HunterKey = key;
        if (Find(key) is { } c)
        {
            c.IsManhuntHunter = true;
            c.Team = ArenaTeam.Bravo;
            c.Name = ManhuntHunterName;
            c.SpriteOverride = ManhuntHunterSpriteId;
        }
    }

    public void ApplyGuestRoundState(ArenaMatchPhase phase, float phaseTimer, float timeRemaining, int roundNumber, string roundHeadline)
    {
        Phase = phase;
        PhaseTimer = phaseTimer;
        TimeRemaining = timeRemaining;
        RoundNumber = Math.Max(1, roundNumber);
        RoundHeadline = roundHeadline ?? "";
    }

    public ArenaMatchState(
        ArenaMatchConfig config,
        ArenaCatalog catalog,
        IReadOnlyDictionary<string, Weapon> weapons,
        LookCatalog? looks = null,
        int seed = 101)
    {
        _catalog = catalog;
        _weapons = weapons;
        _looks = looks;
        Config = config.Sanitize(catalog.Maps);
        MapDef = catalog.GetMap(Config.MapId);
        TimeRemaining = Config.TimeLimitSeconds;
        _rng = new Random(seed);
        _seed = seed;
        Streaks = new ArenaStreakSystem(seed + 7);
    }

    public void ClearEvents() => _events.Clear();

    public ArenaCombatant? Find(string? key) =>
        !string.IsNullOrWhiteSpace(key) && _byKey.TryGetValue(key, out var c) ? c : null;

    /// <summary>
    /// Replaying a recording: sets the clock and score as recorded instead of simulating them, so the
    /// observation's time-left and score-line features match what the fighter faced.
    /// </summary>
    public void ApplyReplayClock(ArenaMatchPhase phase, float timeRemaining, int round, int alphaScore, int bravoScore)
    {
        Phase = phase;
        TimeRemaining = timeRemaining;
        RoundNumber = round;
        AlphaScore = alphaScore;
        BravoScore = bravoScore;
    }

    public ArenaCombatant? FindPlayer(int simId) => Find(ArenaCombatant.PlayerKey(simId));
    public ArenaCombatant? FindBot(string botId) => Find(ArenaCombatant.BotKey(botId));

    public void InitializeFromLobby(ArenaLobbyState lobby, TileMap? tileMap = null)
    {
        _combatants.Clear();
        _byKey.Clear();
        _killFeed.Clear();
        _events.Clear();
        Radar.Clear();
        Streaks.Clear();
        Medals.Reset();
        AlphaScore = 0;
        BravoScore = 0;
        RoundNumber = 1;
        RoundHeadline = "";
        HunterKey = "";
        Phase = ArenaMatchPhase.Warmup;
        PhaseTimer = WarmupSeconds;
        TimeRemaining = Config.TimeLimitSeconds;
        _lastCountdownNumber = 4;
        _royaleEndTimer = -1f;

        // Add human players
        foreach (var member in lobby.Members)
        {
            var team = Config.IsTeamMode
                ? (member.Team == ArenaTeam.Bravo ? ArenaTeam.Bravo : ArenaTeam.Alpha)
                : Config.IsManhunt ? ArenaTeam.Alpha : ArenaTeam.None;
            var c = new ArenaCombatant(
                ArenaCombatant.PlayerKey(member.SimId),
                member.SimId,
                null,
                member.Name,
                team,
                member.Loadout)
            {
                Look = member.Look
            };
            c.PrepareForSpawn(Config.BaseMaxHealth);
            AddCombatant(c);
        }

        // Spawn bots with balanced teams (TDM), hunted (Manhunt), or solo (FFA/Gun Game/Flashlight)
        var callsigns = _catalog.Bots.Callsigns;
        var outfits = _catalog.Bots.Outfits;
        var headgear = _catalog.Bots.Headgear;
        var primaries = _catalog.Bots.PrimaryWeapons;
        var secondaries = _catalog.Bots.SecondaryWeapons;
        var perks = ArenaPerks.All;

        for (int i = 0; i < Config.BotCount; i++)
        {
            string botId = $"{BotIdPrefix}{i + 1}";
            string name = callsigns.Count > 0 ? callsigns[i % callsigns.Count] : $"Bot {i + 1}";
            if (i >= callsigns.Count)
                name = $"{name}-{(i / callsigns.Count) + 1}";

            ArenaTeam team = Config.IsManhunt ? ArenaTeam.Alpha : ArenaTeam.None;
            if (Config.IsTeamMode)
            {
                int alpha = _combatants.Count(x => x.Team == ArenaTeam.Alpha);
                int bravo = _combatants.Count(x => x.Team == ArenaTeam.Bravo);
                team = alpha <= bravo ? ArenaTeam.Alpha : ArenaTeam.Bravo;
            }

            string pri = primaries.Count > 0 ? primaries[_rng.Next(primaries.Count)] : "rifle";
            string sec = secondaries.Count > 0 ? secondaries[_rng.Next(secondaries.Count)] : "pistol";
            string perk = perks[_rng.Next(perks.Count)].Id;
            string outfit = outfits.Count > 0 ? outfits[_rng.Next(outfits.Count)] : "mil_woodland";
            string hat = headgear.Count > 0 ? headgear[_rng.Next(headgear.Count)] : "helmet_steel";

            var botLoadout = new LoadoutDef($"bot_{i + 1}", name, pri, sec, perk, outfit, hat);
            var bot = new ArenaCombatant(ArenaCombatant.BotKey(botId), -1, botId, name, team, botLoadout);
            if (_looks is not null)
            {
                var baseLook = _looks.Random(_rng.Next);
                bot.Look = _looks.Normalize(baseLook with { Outfit = outfit, Headgear = hat });
            }
            bot.PrepareForSpawn(Config.BaseMaxHealth);
            AddCombatant(bot);
        }

        if (Config.IsBattleRoyale)
        {
            PrepareRoyaleDeploy(tileMap);
            return;
        }

        if (Config.IsManhunt && _combatants.Count > 0)
        {
            AssignManhuntRoles();
            PrepareManhuntRoundCombatants(tileMap, emitRespawnEvents: false);
            return;
        }

        // Place initial spawns
        int ts = tileMap?.TileSize ?? 16;
        var placed = new List<CombatantPosition>();
        foreach (var c in _combatants)
        {
            var tile = ArenaSpawnPicker.PickSpawn(MapDef, tileMap, Config.Mode, c.Team, c.Key, placed, _rng);
            c.X = (tile.X + 0.5f) * ts;
            c.Y = (tile.Y + 0.5f) * ts;
            placed.Add(new CombatantPosition(c.Key, c.Team, c.X, c.Y, true));
        }
    }

    private void AssignManhuntRoles()
    {
        foreach (var c in _combatants)
        {
            c.IsManhuntHunter = false;
            c.Team = ArenaTeam.Alpha;
            c.SpriteOverride = null;
        }

        ArenaCombatant? chosen = null;
        string requested = Config.ManhuntHunterKey?.Trim() ?? "";
        if (string.Equals(requested, "bot", StringComparison.OrdinalIgnoreCase))
        {
            var bots = _combatants.Where(c => c.IsBot).ToList();
            if (bots.Count > 0)
                chosen = bots[_rng.Next(bots.Count)];
        }
        else if (!string.IsNullOrEmpty(requested) && !string.Equals(requested, "random", StringComparison.OrdinalIgnoreCase))
        {
            chosen = Find(requested);
        }

        chosen ??= _combatants[_rng.Next(_combatants.Count)];
        RegisterManhuntHunter(chosen.Key);
    }

    private void PrepareManhuntRoundCombatants(TileMap? tileMap, bool emitRespawnEvents)
    {
        int huntedCount = Math.Max(1, _combatants.Count - 1);
        int hunterMaxHp = ManhuntHunterMaxHealth(huntedCount);
        int ts = tileMap?.TileSize ?? 16;
        var placed = new List<CombatantPosition>();

        // Place Hunted first on Alpha spawns, then Piggy far across on Bravo spawns.
        foreach (var c in _combatants.OrderBy(x => x.IsManhuntHunter ? 1 : 0))
        {
            if (c.Departed)
                continue;
            int maxHp = c.IsManhuntHunter ? hunterMaxHp : Config.BaseMaxHealth;
            c.PrepareForSpawn(maxHp, armorOverride: 0);
            var tile = ArenaSpawnPicker.PickSpawn(MapDef, tileMap, Config.Mode, c.Team, c.Key, placed, _rng);
            c.X = (tile.X + 0.5f) * ts;
            c.Y = (tile.Y + 0.5f) * ts;
            placed.Add(new CombatantPosition(c.Key, c.Team, c.X, c.Y, true));
            if (emitRespawnEvents)
                _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.CombatantRespawned, c.Key, "", "", 0, c.X, c.Y));
        }
    }

    public void AddCombatant(ArenaCombatant c)
    {
        if (_byKey.ContainsKey(c.Key)) return;
        _combatants.Add(c);
        _byKey[c.Key] = c;
    }

    public (string Primary, string Secondary) EffectiveWeaponsFor(ArenaCombatant c)
    {
        if (Config.IsManhunt)
        {
            string w = c.IsManhuntHunter ? ManhuntHunterWeaponId : ManhuntHuntedWeaponId;
            return (w, w);
        }
        if (Config.Mode == ArenaModeKind.GunGame)
        {
            string w = _catalog.GunGameWeaponForTier(c.GunGameTier);
            return (w, "combat_knife");
        }
        if (Config.IsBattleRoyale)
            return RoyaleWeaponsFor(c);
        return Config.ResolveWeapons(c.Loadout);
    }

    public string ActiveWeaponIdFor(ArenaCombatant c)
    {
        var (pri, sec) = EffectiveWeaponsFor(c);
        if (Config.Mode is ArenaModeKind.GunGame or ArenaModeKind.Manhunt)
            return pri;
        return c.ActivePrimary ? pri : sec;
    }

    public bool CanDamage(ArenaCombatant attacker, ArenaCombatant victim)
    {
        if (string.Equals(attacker.Key, victim.Key, StringComparison.OrdinalIgnoreCase))
            return true; // self-damage (RPG)
        if (!Config.HasTeams || Config.FriendlyFire)
            return true;
        return attacker.Team != victim.Team;
    }

    public void RecordDamage(string? attackerKey, string victimKey, int amount)
    {
        if (amount <= 0) return;
        var victim = Find(victimKey);
        if (victim is null || !victim.Alive) return;
        victim.TimeSinceDamaged = 0f;
        victim.RegenCarry = 0f;
        if (!string.IsNullOrWhiteSpace(attackerKey) && !string.Equals(attackerKey, victimKey, StringComparison.OrdinalIgnoreCase))
        {
            victim.LastDamagedByKey = attackerKey;
            victim.LastDamagedByTime = 5.0f;
        }
    }

    public void RecordShotForRadar(string shooterKey, float x, float y, string weaponId)
    {
        if (Config.UsesBlackoutDarkness)
            return;
        if (_weapons.TryGetValue(weaponId, out var w))
            Radar.RecordShot(shooterKey, x, y, w);
    }

    public void RecordKill(
        string? killerKey,
        string victimKey,
        string weaponId,
        bool headshot = false,
        bool directImpact = false)
    {
        if (Phase != ArenaMatchPhase.Playing)
            return;
        var victim = Find(victimKey);
        if (victim is null || !victim.Alive)
            return;

        var killer = Find(killerKey);
        bool isSelfKill = killer is null || string.Equals(killer.Key, victim.Key, StringComparison.OrdinalIgnoreCase);
        _weapons.TryGetValue(weaponId, out var weapon);
        bool isMelee = weapon?.IsMelee == true || string.Equals(weaponId, "combat_knife", StringComparison.OrdinalIgnoreCase);
        bool isExplosive = weapon?.IsExplosive == true || string.Equals(weaponId, "mortar", StringComparison.OrdinalIgnoreCase);
        string weaponName = KillWeaponName(weaponId, weapon);

        victim.SnapshotKiller(isSelfKill ? null : killer);
        int victimPrevStreak = victim.CurrentStreak;
        victim.Alive = false;
        victim.Health = 0;
        victim.Deaths++;
        victim.CurrentStreak = 0;
        victim.RespawnTimer = Config.IsManhunt || Config.IsBattleRoyale ? 0f : RespawnSeconds;
        if (Config.IsBattleRoyale)
            AssignRoyalePlacement(victim);

        // Assist credit
        if (!string.IsNullOrWhiteSpace(victim.LastDamagedByKey) &&
            victim.LastDamagedByTime > 0f &&
            !string.Equals(victim.LastDamagedByKey, killer?.Key, StringComparison.OrdinalIgnoreCase))
        {
            var assister = Find(victim.LastDamagedByKey);
            if (assister is not null && (!Config.HasTeams || assister.Team != victim.Team))
                assister.Assists++;
        }

        bool gunGameDemoted = false;
        if (isSelfKill)
        {
            victim.KillerCamX = victim.X;
            victim.KillerCamY = victim.Y;
            victim.KillerCamName = IsStormWeapon(weaponId) ? "The Storm" : victim.Name;
            victim.KillerCamWeapon = weaponName;
            if (Config.Mode == ArenaModeKind.GunGame && victim.GunGameTier > 0)
            {
                victim.GunGameTier--;
                gunGameDemoted = true;
                _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.GunGameTierChanged, victim.Key, "", _catalog.GunGameWeaponForTier(victim.GunGameTier), victim.GunGameTier));
            }
        }
        else
        {
            bool teamKill = Config.HasTeams && killer!.Team == victim.Team && killer.Team != ArenaTeam.None;
            victim.LastKillerKey = killer!.Key;
            victim.KillerCamX = killer.X;
            victim.KillerCamY = killer.Y;
            victim.KillerCamName = killer.Name;
            victim.KillerCamWeapon = weaponName;

            if (!teamKill)
            {
                killer.Kills++;
                killer.KillsByVictim[victim.Key] = killer.KillsOn(victim.Key) + 1;
                killer.CurrentStreak++;
                if (killer.CurrentStreak > killer.BestStreak)
                    killer.BestStreak = killer.CurrentStreak;
                if (headshot) killer.Headshots++;
                if (isMelee) killer.MeleeKills++;
                if (isExplosive) killer.ExplosiveKills++;

                if (killer.RapidKillWindow > 0f)
                    killer.RapidKillCount++;
                else
                    killer.RapidKillCount = 1;
                killer.RapidKillWindow = ArenaMedalTracker.MultiKillWindow;

                // Mode scoring
                if (Config.Mode == ArenaModeKind.TeamDeathmatch)
                {
                    if (killer.Team == ArenaTeam.Alpha) AlphaScore++;
                    else if (killer.Team == ArenaTeam.Bravo) BravoScore++;
                }
                else if (Config.Mode == ArenaModeKind.GunGame)
                {
                    string requiredWeapon = _catalog.GunGameWeaponForTier(killer.GunGameTier);
                    bool killedWithTierWeapon = string.Equals(weaponId, requiredWeapon, StringComparison.OrdinalIgnoreCase);

                    // Knife humiliation demotes the victim!
                    if (isMelee && !killedWithTierWeapon && victim.GunGameTier > 0)
                    {
                        victim.GunGameTier--;
                        gunGameDemoted = true;
                        _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.GunGameTierChanged, victim.Key, "", _catalog.GunGameWeaponForTier(victim.GunGameTier), victim.GunGameTier));
                    }

                    if (killedWithTierWeapon)
                    {
                        killer.GunGameTier++;
                        string nextWeapon = killer.GunGameTier < _catalog.GunGameLadder.Count
                            ? _catalog.GunGameWeaponForTier(killer.GunGameTier)
                            : "";
                        _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.GunGameTierChanged, killer.Key, "", nextWeapon, killer.GunGameTier));
                    }
                }

                // Killstreaks (disabled in Gun Game, Manhunt, or when modifier off)
                bool streaksAllowed = Config.AllowsKillstreaks;
                var unlocked = Streaks.OnKillEarned(killer, streaksAllowed);
                if (unlocked != ArenaStreakKind.None)
                {
                    _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.StreakEarned, killer.Key, "", ArenaStreakSystem.StreakName(unlocked), (int)unlocked));
                    if (killer.SimId == LocalViewerSimId && !killer.IsBot)
                        Medals.Enqueue($"streak_{(int)unlocked}", $"{ArenaStreakSystem.StreakName(unlocked).ToUpperInvariant()} READY", "Activate killstreak", "gold");
                }

                // Arcade medals
                bool isLocal = !killer.IsBot && killer.SimId == LocalViewerSimId;
                Medals.RecordKill(killer, victim, headshot, isMelee, directImpact, victimPrevStreak, gunGameDemoted, isLocal);
            }
        }

        _killFeed.Insert(0, new KillFeedEntry(
            isSelfKill ? (IsStormWeapon(weaponId) ? "Storm" : victim.Name) : killer!.Name,
            isSelfKill ? victim.Team : killer!.Team,
            victim.Name,
            victim.Team,
            weaponName,
            headshot,
            isMelee,
            isExplosive,
            gunGameDemoted,
            KillFeedDuration));
        if (_killFeed.Count > 5)
            _killFeed.RemoveAt(_killFeed.Count - 1);

        _events.Add(new ArenaMatchEvent(
            ArenaMatchEventKind.CombatantKilled,
            killer?.Key ?? victim.Key,
            victim.Key,
            weaponId,
            headshot ? 1 : 0,
            victim.X,
            victim.Y));

        CheckWinConditions();
    }

    /// <summary>
    /// LAN host: a player left the battleground (quit the match, walked out, disconnected). They stop counting:
    /// no respawn, no Manhunt head count, and bots stop hunting their last position.
    /// </summary>
    public bool MarkDeparted(string key)
    {
        var c = Find(key);
        if (c is null || c.IsBot || c.Departed)
            return false;
        bool wasAlive = c.Alive;
        c.Departed = true;
        c.Alive = false;
        c.Health = 0;
        c.ArmorHp = 0;
        c.RespawnTimer = 0f;
        if (Config.IsBattleRoyale && wasAlive)
            AssignRoyalePlacement(c);
        CheckWinConditions();
        return true;
    }

    /// <summary>
    /// LAN guest: the host confirmed a kill. Mirrors what the player sees (kill feed, killer cam, medals, the
    /// victim falling) without touching scores, which arrive in the host's snapshot. Never ends the match.
    /// </summary>
    public void ApplyRemoteKill(string? killerKey, string victimKey, string weaponId, bool headshot, bool directImpact,
        int killerHealth = -1, int killerArmor = -1, int killerMaxHealth = -1, int placement = 0)
    {
        var victim = Find(victimKey);
        if (victim is null)
            return;
        var killer = Find(killerKey);
        bool isSelfKill = killer is null || string.Equals(killer.Key, victim.Key, StringComparison.OrdinalIgnoreCase);
        _weapons.TryGetValue(weaponId, out var weapon);
        bool isMelee = weapon?.IsMelee == true || string.Equals(weaponId, "combat_knife", StringComparison.OrdinalIgnoreCase);
        bool isExplosive = weapon?.IsExplosive == true || string.Equals(weaponId, "mortar", StringComparison.OrdinalIgnoreCase);
        string weaponName = KillWeaponName(weaponId, weapon);

        int victimPrevStreak = victim.CurrentStreak;
        victim.Alive = false;
        victim.Health = 0;
        victim.CurrentStreak = 0;
        var cam = isSelfKill ? victim : killer!;
        victim.KillerCamX = cam.X;
        victim.KillerCamY = cam.Y;
        victim.KillerCamName = isSelfKill && IsStormWeapon(weaponId) ? "The Storm" : cam.Name;
        victim.KillerCamWeapon = weaponName;
        victim.KillerHealthAtKill = isSelfKill ? -1 : killerHealth;
        victim.KillerArmorAtKill = isSelfKill ? -1 : killerArmor;
        victim.KillerMaxHealthAtKill = isSelfKill ? -1 : killerMaxHealth;
        if (victim.Royale is { } kit && placement > 0)
            kit.Placement = placement;
        if (!isSelfKill)
            victim.LastKillerKey = killer!.Key;

        bool teamKill = !isSelfKill && Config.HasTeams && killer!.Team == victim.Team && killer.Team != ArenaTeam.None;
        if (!isSelfKill && !teamKill)
        {
            killer!.CurrentStreak++;
            killer.RapidKillCount = killer.RapidKillWindow > 0f ? killer.RapidKillCount + 1 : 1;
            killer.RapidKillWindow = ArenaMedalTracker.MultiKillWindow;
            bool isLocal = !killer.IsBot && killer.SimId == LocalViewerSimId;
            Medals.RecordKill(killer, victim, headshot, isMelee, directImpact, victimPrevStreak, false, isLocal);
        }

        _killFeed.Insert(0, new KillFeedEntry(
            isSelfKill && IsStormWeapon(weaponId) ? "Storm" : cam.Name, cam.Team, victim.Name, victim.Team, weaponName, headshot, isMelee, isExplosive, false, KillFeedDuration));
        if (_killFeed.Count > 5)
            _killFeed.RemoveAt(_killFeed.Count - 1);
    }

    /// <summary>LAN guest: the host started a killstreak for <paramref name="combatantKey"/>; run it here too.</summary>
    public void ApplyRemoteStreak(string combatantKey, ArenaStreakKind kind, float targetX, float targetY)
    {
        if (kind == ArenaStreakKind.None || Find(combatantKey) is not { } c)
            return;
        Streaks.Activate(kind, c, targetX, targetY);   // clears the ready flag it spends
    }

    public ArenaStreakKind TryActivateStreak(string combatantKey, float targetX, float targetY)
    {
        if (Phase != ArenaMatchPhase.Playing)
            return ArenaStreakKind.None;
        var c = Find(combatantKey);
        if (c is null || !c.Alive)
            return ArenaStreakKind.None;
        var kind = Streaks.ActivateHighestReady(c, targetX, targetY);
        if (kind != ArenaStreakKind.None)
        {
            _events.Add(new ArenaMatchEvent(
                ArenaMatchEventKind.StreakActivated,
                c.Key,
                "",
                ArenaStreakSystem.StreakName(kind),
                (int)kind,
                targetX,
                targetY));
        }
        return kind;
    }

    /// <summary>
    /// What a LAN guest's copy runs each frame (the host steps the real match): medal popups, kill feed decay
    /// and multi-kill windows.
    /// </summary>
    public void StepPresentation(float dt)
    {
        Medals.Step(dt);

        for (int i = _killFeed.Count - 1; i >= 0; i--)
        {
            var e = _killFeed[i] with { Remaining = _killFeed[i].Remaining - dt };
            if (e.Remaining <= 0f) _killFeed.RemoveAt(i);
            else _killFeed[i] = e;
        }

        foreach (var c in _combatants)
        {
            if (c.RapidKillWindow > 0f)
            {
                c.RapidKillWindow = MathF.Max(0f, c.RapidKillWindow - dt);
                if (c.RapidKillWindow <= 0f) c.RapidKillCount = 0;
            }
        }
    }

    public void Step(float dt, TileMap? tileMap)
    {
        Medals.Step(dt);

        for (int i = _killFeed.Count - 1; i >= 0; i--)
        {
            var e = _killFeed[i] with { Remaining = _killFeed[i].Remaining - dt };
            if (e.Remaining <= 0f) _killFeed.RemoveAt(i);
            else _killFeed[i] = e;
        }

        if (Phase == ArenaMatchPhase.Warmup)
        {
            PhaseTimer -= dt;
            int ceil = (int)MathF.Ceiling(MathF.Max(0f, PhaseTimer));
            if (ceil < _lastCountdownNumber && ceil >= 1)
            {
                _lastCountdownNumber = ceil;
                _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.CountdownTick, Value: ceil));
            }
            if (PhaseTimer <= 0f)
            {
                Phase = ArenaMatchPhase.Playing;
                PhaseTimer = 0f;
                if (Config.IsBattleRoyale)
                    DeployRoyale();
                _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.MatchStarted));
            }
            return;
        }

        if (Phase == ArenaMatchPhase.RoundEnd)
        {
            PhaseTimer -= dt;
            if (PhaseTimer <= 0f)
                StartNextManhuntRound(tileMap);
            return;
        }

        if (Phase == ArenaMatchPhase.PostMatch)
        {
            PhaseTimer = MathF.Max(0f, PhaseTimer - dt);
            return;
        }

        // Playing phase
        TimeRemaining = MathF.Max(0f, TimeRemaining - dt);
        if (Config.IsBattleRoyale)
            StepRoyaleRules(dt);

        var viewer = FindPlayer(LocalViewerSimId);
        bool viewerUav = viewer is not null && Streaks.HasUavFor(viewer.Key, viewer.Team, Config.IsTeamMode);
        Radar.Step(dt, viewerUav, viewer?.Key ?? "", viewer?.Team ?? ArenaTeam.None, Config.IsTeamMode, _combatants);

        var impacts = Streaks.Step(dt);
        foreach (var imp in impacts)
        {
            _events.Add(new ArenaMatchEvent(
                ArenaMatchEventKind.MortarImpact,
                imp.OwnerKey,
                "",
                "mortar",
                imp.BlastDamage,
                imp.X,
                imp.Y));
        }

        // Step combatant timers, regen, and respawns
        int ts = tileMap?.TileSize ?? 16;
        var positions = _combatants.Select(c => new CombatantPosition(c.Key, c.Team, c.X, c.Y, c.Alive)).ToList();

        foreach (var c in _combatants)
        {
            if (c.RapidKillWindow > 0f)
            {
                c.RapidKillWindow = MathF.Max(0f, c.RapidKillWindow - dt);
                if (c.RapidKillWindow <= 0f) c.RapidKillCount = 0;
            }
            if (c.LastDamagedByTime > 0f)
                c.LastDamagedByTime = MathF.Max(0f, c.LastDamagedByTime - dt);

            if (!c.Alive)
            {
                if (Config.IsManhunt || Config.IsBattleRoyale || c.Departed)
                    continue; // No mid-round respawns in Manhunt; a player who left is gone
                c.RespawnTimer -= dt;
                if (c.RespawnTimer <= 0f)
                {
                    var tile = ArenaSpawnPicker.PickSpawn(MapDef, tileMap, Config.Mode, c.Team, c.Key, positions, _rng);
                    c.X = (tile.X + 0.5f) * ts;
                    c.Y = (tile.Y + 0.5f) * ts;
                    c.PrepareForSpawn(Config.BaseMaxHealth);
                    _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.CombatantRespawned, c.Key, "", "", 0, c.X, c.Y));
                }
                continue;
            }

            c.SpawnProtection = MathF.Max(0f, c.SpawnProtection - dt);
            c.TimeSinceDamaged += dt;

            // COD-style automatic health regen (disabled in Hardcore and for Manhunt's Piggy boss HP)
            if (!Config.Hardcore && !Config.IsBattleRoyale && !(Config.IsManhunt && c.IsManhuntHunter) && c.Health > 0 && c.Health < c.MaxHealth)
            {
                float delay = BaseRegenDelay * c.Perk.RegenDelayScale;
                if (c.TimeSinceDamaged >= delay)
                {
                    c.RegenCarry += BaseRegenRate * c.Perk.RegenRateScale * dt;
                    int heal = (int)c.RegenCarry;
                    if (heal > 0)
                    {
                        c.RegenCarry -= heal;
                        c.Health = Math.Min(c.MaxHealth, c.Health + heal);
                    }
                }
            }
        }

        if (TimeRemaining <= 0f && !Config.IsBattleRoyale)
        {
            if (Config.IsManhunt)
                CompleteManhuntRound(hunterWon: false, "TIME UP — HUNTED SURVIVE!");
            else
                EndMatch();
        }
    }

    public void CheckWinConditions()
    {
        if (Phase != ArenaMatchPhase.Playing)
            return;

        if (Config.IsBattleRoyale)
        {
            if (RoyaleAliveCount <= 1)
                EndMatch();
            return;
        }

        if (Config.IsManhunt)
        {
            if (Hunter is { Alive: false })
                CompleteManhuntRound(hunterWon: false, "PIGGY SLAIN — HUNTED WIN ROUND!");
            else if (AliveHuntedCount == 0 && TotalHuntedCount > 0)
                CompleteManhuntRound(hunterWon: true, "PIGGY CLAIMS THE ROUND!");
            return;
        }

        if (Config.Mode == ArenaModeKind.TeamDeathmatch)
        {
            if (AlphaScore >= Config.ScoreLimit || BravoScore >= Config.ScoreLimit)
                EndMatch();
        }
        else if (Config.Mode is ArenaModeKind.FreeForAll or ArenaModeKind.Flashlight)
        {
            if (_combatants.Any(c => c.Kills >= Config.ScoreLimit))
                EndMatch();
        }
        else if (Config.Mode == ArenaModeKind.GunGame)
        {
            int targetTier = Math.Max(1, _catalog.GunGameLadder.Count);
            if (_combatants.Any(c => c.GunGameTier >= targetTier))
                EndMatch();
        }
    }

    private void CompleteManhuntRound(bool hunterWon, string headline)
    {
        if (Phase != ArenaMatchPhase.Playing)
            return;

        if (hunterWon) BravoScore++;
        else AlphaScore++;

        RoundHeadline = headline;
        _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.RoundEnded, hunterWon ? HunterKey : "", "", headline, hunterWon ? 2 : 1));

        if (BravoScore >= ArenaMatchConfig.ManhuntRoundsToWin || AlphaScore >= ArenaMatchConfig.ManhuntRoundsToWin)
        {
            EndMatch();
        }
        else
        {
            Phase = ArenaMatchPhase.RoundEnd;
            PhaseTimer = RoundEndSeconds;
        }
    }

    private void StartNextManhuntRound(TileMap? tileMap)
    {
        RoundNumber++;
        RoundHeadline = "";
        _killFeed.Clear();
        TimeRemaining = Config.TimeLimitSeconds;
        Phase = ArenaMatchPhase.Warmup;
        PhaseTimer = WarmupSeconds;
        _lastCountdownNumber = 4;

        PrepareManhuntRoundCombatants(tileMap, emitRespawnEvents: true);
        _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.RoundStarted, HunterKey, "", $"Round {RoundNumber}", RoundNumber));
    }

    public IReadOnlyList<ArenaCombatant> RankedStandings()
    {
        if (Config.IsBattleRoyale)
            return RoyaleStandings();
        return Config.Mode == ArenaModeKind.GunGame
            ? _combatants.OrderByDescending(c => c.GunGameTier).ThenByDescending(c => c.Kills).ThenBy(c => c.Deaths).ToList()
            : _combatants.OrderByDescending(c => c.Kills).ThenBy(c => c.Deaths).ThenByDescending(c => c.Assists).ToList();
    }

    public void EndMatch()
    {
        if (Phase == ArenaMatchPhase.PostMatch)
            return;

        Phase = ArenaMatchPhase.PostMatch;
        PhaseTimer = PostMatchSeconds;

        var ranked = RankedStandings();
        if (Config.IsManhunt)
        {
            if (BravoScore > AlphaScore)
            {
                WinningTeam = ArenaTeam.Bravo;
                WinningCombatantKey = HunterKey;
                WinnerHeadline = $"PIGGY WINS MANHUNT  {BravoScore} - {AlphaScore}";
            }
            else if (AlphaScore > BravoScore)
            {
                WinningTeam = ArenaTeam.Alpha;
                WinnerHeadline = $"HUNTED WIN MANHUNT  {AlphaScore} - {BravoScore}";
            }
            else
            {
                WinningTeam = ArenaTeam.None;
                WinnerHeadline = $"MANHUNT DRAW  {AlphaScore} - {BravoScore}";
            }
        }
        else if (Config.Mode == ArenaModeKind.TeamDeathmatch)
        {
            if (AlphaScore > BravoScore)
            {
                WinningTeam = ArenaTeam.Alpha;
                WinnerHeadline = $"ALPHA TEAM WINS  {AlphaScore} - {BravoScore}";
            }
            else if (BravoScore > AlphaScore)
            {
                WinningTeam = ArenaTeam.Bravo;
                WinnerHeadline = $"BRAVO TEAM WINS  {BravoScore} - {AlphaScore}";
            }
            else
            {
                WinningTeam = ArenaTeam.None;
                WinnerHeadline = $"DRAW  {AlphaScore} - {BravoScore}";
            }
        }
        else if (Config.IsBattleRoyale)
        {
            FinishRoyale(ranked);
        }
        else if (ranked.Count > 0)
        {
            var top = ranked[0];
            WinningCombatantKey = top.Key;
            WinnerHeadline = Config.Mode == ArenaModeKind.GunGame
                ? $"{top.Name.ToUpperInvariant()} WINS GUN GAME!"
                : $"{top.Name.ToUpperInvariant()} WINS  ({top.Kills} KILLS)";
        }

        PostMatchAwards = ArenaMedalTracker.BuildPostMatchAwards(_combatants, Config.Mode);

        var local = FindPlayer(LocalViewerSimId);
        if (local is not null)
        {
            bool won = Config.HasTeams
                ? (WinningTeam != ArenaTeam.None && local.Team == WinningTeam)
                : string.Equals(WinningCombatantKey, local.Key, StringComparison.OrdinalIgnoreCase);
            int rank = Math.Max(1, ranked.ToList().FindIndex(c => c.Key == local.Key) + 1);
            LocalPayout = ArenaPayout.Calculate(local, won, rank, Config.BotDifficulty);
            LocalWon = won;
            LocalRank = rank;
        }

        _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.MatchEnded, WinningCombatantKey, "", WinnerHeadline));
    }
}
