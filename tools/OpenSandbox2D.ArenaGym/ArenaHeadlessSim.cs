using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.ArenaGym;

/// <summary>
/// Headless, deterministic Arena simulation wrapper used by RL training, Behavioral Cloning
/// demonstration collection, and head-to-head bot evaluation. Mirrors live <c>Game1.Arena.cs</c>
/// physics, CombatSystem ballistics, ArenaMatchState rules, Flashlight vision cones, Manhunt
/// Hunter/Hunted roles, armor absorption, killstreaks, and respawns bit-for-bit.
/// </summary>
public sealed class ArenaHeadlessSim
{
    public const string LearnerBotId = "arena_bot_1";
    public const float DecisionDt = 0.05f;     // 20 Hz policy step
    public const float PhysicsSubDt = 0.025f;  // 40 Hz physics/combat substeps
    public const int PhysicsSubSteps = 2;

    public readonly ArenaCatalog Catalog;
    public readonly IReadOnlyDictionary<string, Weapon> Weapons;
    public readonly CombatConfig CombatCfg;
    public readonly TileMap[] Maps;
    public readonly string[] AllTrainableWeapons;

    private ArenaMatchState _match = null!;
    private TileMap _map = null!;
    private CombatSystem _combat = null!;
    private ArenaBotBrain _brain = null!;
    private readonly List<Npc> _botNpcs = new();
    private readonly Player _dummyPlayer = new(-99, -9999f, -9999f);
    private readonly float[] _obsBuf = new float[ArenaNeuralPolicy.ObsDim];

    private ArenaNeuralAction _pendingLearnerAction;
    private float _episodeTimeLeft;
    private float _stallTimer;
    private float _prevNearestPreyDist;
    private int _learnerKills;
    private int _learnerDeaths;
    private int _learnerPrevTier;
    private float _learnerDmgDealt;
    private float _learnerDmgTaken;
    private int _manhuntRoundsWon;
    private int _manhuntRoundsLost;
    private bool _done;
    private bool _won;

    /// <summary>When true, collects per-decision-tick shots and kills for replay/heatmap telemetry.</summary>
    public bool RecordFrameEvents { get; set; }
    public List<(string ShooterId, float X, float Y, float AimAngle, string WeaponId)> FrameShots { get; } = new();
    public List<(string KillerId, string VictimId, float X, float Y, string WeaponId)> FrameKills { get; } = new();

    public ArenaMatchState Match => _match;
    public TileMap CurrentMap => _map;
    public ArenaBotBrain Brain => _brain;
    public IReadOnlyList<Npc> BotNpcs => _botNpcs;
    public int LearnerKills => _learnerKills;
    public int LearnerDeaths => _learnerDeaths;
    public float LearnerDmgDealt => _learnerDmgDealt;
    public float LearnerDmgTaken => _learnerDmgTaken;
    public bool IsDone => _done;
    public bool LearnerWon => _won;

    public readonly record struct StepResult(
        float Reward,
        bool Done,
        bool Respawned,
        int Kills,
        int Deaths,
        float DmgDealt,
        float DmgTaken,
        bool Won);

    public ArenaHeadlessSim(string repoRoot)
    {
        var dataDir = Path.Combine(repoRoot, "content", "data");
        var mapsDir = Path.Combine(repoRoot, "content", "maps");
        Catalog = ArenaCatalog.LoadFromDataDir(dataDir);
        Weapons = WeaponCatalog.LoadFromFile(Path.Combine(dataDir, "weapons.json"));
        CombatCfg = CombatConfig.LoadFromFile(Path.Combine(dataDir, "combat.json"));

        Maps = new TileMap[Catalog.Maps.Count];
        for (int i = 0; i < Catalog.Maps.Count; i++)
            Maps[i] = MapLoader.LoadFromFile(Path.Combine(mapsDir, Catalog.Maps[i].Id + ".json"));

        // Every weapon playable in Arena (Gun Game ladder + bot catalog weapons)
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();
        foreach (var wid in Catalog.GunGameLadder
            .Concat(Catalog.Bots.PrimaryWeapons)
            .Concat(Catalog.Bots.SecondaryWeapons))
        {
            if (Weapons.ContainsKey(wid) && set.Add(wid))
                list.Add(wid);
        }
        AllTrainableWeapons = list.ToArray();
    }

    public static string FindRepoRoot(string? startDir = null)
    {
        var dir = new DirectoryInfo(startDir ?? Directory.GetCurrentDirectory());
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "weapons.json")))
                return dir.FullName;
            dir = dir.Parent;
        }
        dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "content", "data", "weapons.json")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate OpenSandbox2D repo root containing content/data/weapons.json");
    }

    /// <summary>
    /// Resets the Arena match for a new episode. If <paramref name="externalLearner"/> is true,
    /// <see cref="LearnerBotId"/> is driven externally via <see cref="StepExternal"/>; otherwise it
    /// uses <paramref name="learnerPolicy"/> (when non-null) or scripted <paramref name="opponentDifficulty"/>.
    /// </summary>
    public ReadOnlySpan<float> Reset(
        int seed,
        ArenaModeKind mode,
        int mapIdx,
        ArenaWeaponRule weaponRule,
        bool learnerIsHunter,
        int botCount,
        BotDifficulty opponentDifficulty,
        ArenaNeuralPolicy? opponentPolicy = null,
        ArenaNeuralPolicy? learnerPolicy = null,
        bool externalLearner = true,
        int episodeSeconds = 50,
        int forcedWeaponIdx = -1,
        float neuralTemp = 0.35f)
    {
        mapIdx = ((mapIdx % Maps.Length) + Maps.Length) % Maps.Length;
        _map = Maps[mapIdx];
        string mapId = Catalog.Maps[mapIdx].Id;

        botCount = Math.Clamp(botCount, 2, 8);
        if (mode == ArenaModeKind.TeamDeathmatch && botCount % 2 != 0)
            botCount = Math.Min(8, botCount + 1);
        if (mode == ArenaModeKind.Manhunt && botCount < 4)
            botCount = 4;

        string hunterKey = mode == ArenaModeKind.Manhunt
            ? (learnerIsHunter ? ArenaCombatant.BotKey(LearnerBotId) : ArenaCombatant.BotKey("arena_bot_2"))
            : "";

        var lighting = mode is ArenaModeKind.Flashlight or ArenaModeKind.Manhunt
            ? ArenaLightingPreset.Flashlight
            : ArenaLightingPreset.Night;

        int scoreLimit = mode switch
        {
            ArenaModeKind.TeamDeathmatch => 25,
            ArenaModeKind.FreeForAll or ArenaModeKind.Flashlight => 15,
            ArenaModeKind.GunGame => 18,
            ArenaModeKind.Manhunt => ArenaMatchConfig.ManhuntRoundsToWin,
            _ => 15
        };

        var config = new ArenaMatchConfig(
            Mode: mode,
            MapId: mapId,
            ScoreLimit: scoreLimit,
            TimeLimitSeconds: Math.Max(60, episodeSeconds),
            BotCount: botCount,
            BotDifficulty: opponentDifficulty,
            Lighting: lighting,
            WeaponRule: mode is ArenaModeKind.GunGame or ArenaModeKind.Manhunt
                ? ArenaWeaponRule.Standard
                : weaponRule,
            KillstreaksEnabled: true,
            ManhuntHunterKey: hunterKey);

        var lobby = new ArenaLobbyState { Config = config };
        _match = new ArenaMatchState(config, Catalog, Weapons, looks: null, seed: seed);
        _match.InitializeFromLobby(lobby, _map);

        // Optional forced weapon on learner (and randomized primaries on opponents) so RL sees every weapon
        if (forcedWeaponIdx >= 0 && forcedWeaponIdx < AllTrainableWeapons.Length
            && mode is not (ArenaModeKind.GunGame or ArenaModeKind.Manhunt)
            && weaponRule == ArenaWeaponRule.Standard)
        {
            var learner = _match.FindBot(LearnerBotId);
            if (learner is not null)
            {
                string forcedW = AllTrainableWeapons[forcedWeaponIdx];
                learner.Loadout = learner.Loadout with { PrimaryWeaponId = forcedW };
            }
        }

        // Skip 3s warmup immediately so episodes start in live combat
        for (int i = 0; i < 35 && _match.Phase == ArenaMatchPhase.Warmup; i++)
            _match.Step(0.1f, _map);
        _match.ClearEvents();

        // Spawn bot NPCs mirroring Game1.Arena.cs
        _botNpcs.Clear();
        foreach (var c in _match.Combatants)
        {
            if (!c.IsBot) continue;
            int tx = Math.Clamp((int)(c.X / _map.TileSize), 1, _map.Width - 2);
            int ty = Math.Clamp((int)(c.Y / _map.TileSize), 1, _map.Height - 2);
            var npc = new Npc(
                c.BotId!, c.Name, c.Name, _map.Id, tx, ty, _map.TileSize,
                dialogueId: "", colorKey: c.Team == ArenaTeam.Bravo ? "coral" : "sky",
                panic: PanicKind.Fight, isBackground: false, maxHealth: c.MaxHealth,
                spriteId: c.SpriteOverride ?? c.BotId!)
            {
                IsDynamic = true,
                ArenaTeam = (int)c.Team,
                ArenaWeaponId = _match.ActiveWeaponIdFor(c),
                ArenaArmorHp = c.ArmorHp,
                Alerted = true,
                X = c.X - Npc.BodyWidth * 0.5f,
                Y = c.Y - Npc.BodyHeight
            };
            _botNpcs.Add(npc);
        }

        // CombatSystem with exact bullet-blocking rules from WorldCombat.cs
        var passThrough = new HashSet<string>(CombatCfg.PassThroughTiles, StringComparer.OrdinalIgnoreCase);
        _combat = new CombatSystem(CombatCfg, Weapons, (tx, ty) =>
            _map.IsBlocked(tx, ty) &&
            !(_map.InBounds(tx, ty) && passThrough.Contains(TileColors.KeyForId(_map.TileAt(tx, ty)) ?? "")),
            seed: seed * 31 + 17);
        _combat.ArenaRules = new ArenaCombatRules
        {
            LocalTeam = (int)ArenaTeam.None,
            FriendlyFire = _match.Config.FriendlyFire,
            HeadshotsOnly = _match.Config.HeadshotsOnly,
            DamageScale = _match.Config.DamageScale,
            IsBotInvulnerable = botId => _match.FindBot(botId)?.SpawnProtection > 0f
        };

        // Configure brain (learner + opponents)
        _brain = new ArenaBotBrain(seed: seed * 13 + 5)
        {
            NeuralTemperature = neuralTemp
        };

        if (externalLearner)
        {
            _brain.ExternalBotIds.Add(LearnerBotId);
            _brain.PerBotDifficulty[LearnerBotId] = BotDifficulty.Neural;
            _brain.ExternalActionProvider = (_, _) => _pendingLearnerAction;
        }
        else if (learnerPolicy is not null)
        {
            _brain.PerBotPolicies[LearnerBotId] = learnerPolicy;
            _brain.PerBotDifficulty[LearnerBotId] = BotDifficulty.Neural;
        }

        if (opponentPolicy is not null)
        {
            foreach (var c in _match.Combatants)
            {
                if (!c.IsBot || string.Equals(c.BotId, LearnerBotId, StringComparison.OrdinalIgnoreCase))
                    continue;
                _brain.PerBotPolicies[c.BotId!] = opponentPolicy;
                _brain.PerBotDifficulty[c.BotId!] = BotDifficulty.Neural;
            }
        }

        _episodeTimeLeft = episodeSeconds;
        _stallTimer = 0f;
        _learnerKills = 0;
        _learnerDeaths = 0;
        _learnerPrevTier = 0;
        _learnerDmgDealt = 0f;
        _learnerDmgTaken = 0f;
        _manhuntRoundsWon = 0;
        _manhuntRoundsLost = 0;
        _done = false;
        _won = false;
        FrameShots.Clear();
        FrameKills.Clear();
        _prevNearestPreyDist = ComputeNearestEnemyDistance(LearnerBotId);

        BuildLearnerObs();
        return _obsBuf;
    }

    public ReadOnlySpan<float> CurrentObs => _obsBuf;

    /// <summary>
    /// Advances the match by one 20 Hz decision tick (<see cref="DecisionDt"/>) for the externally
    /// controlled learner bot. Automatically fast-forwards respawn/round-end downtime so RL never
    /// wastes rollout steps while dead.
    /// </summary>
    public StepResult StepExternal(ArenaNeuralAction action)
    {
        if (_done)
            return new StepResult(0f, true, false, _learnerKills, _learnerDeaths, _learnerDmgDealt, _learnerDmgTaken, _won);

        _pendingLearnerAction = action;
        float reward = 0f;
        bool respawned = false;

        var learner = _match.FindBot(LearnerBotId);
        var learnerNpc = FindBotNpc(LearnerBotId);
        if (learner is null || learnerNpc is null)
        {
            _done = true;
            return new StepResult(0f, true, false, _learnerKills, _learnerDeaths, _learnerDmgDealt, _learnerDmgTaken, false);
        }

        int killsBefore = _learnerKills;
        int deathsBefore = _learnerDeaths;
        float dealtBefore = _learnerDmgDealt;
        float takenBefore = _learnerDmgTaken;
        int roundsWonBefore = _manhuntRoundsWon;
        int roundsLostBefore = _manhuntRoundsLost;

        // Run the 20 Hz decision step (2 x 0.025s physics substeps)
        if (RecordFrameEvents)
        {
            FrameShots.Clear();
            FrameKills.Clear();
        }
        for (int s = 0; s < PhysicsSubSteps && !_done; s++)
            StepPhysicsSubtick(PhysicsSubDt);

        // Shaping on live tick
        float dealtDelta = _learnerDmgDealt - dealtBefore;
        float takenDelta = _learnerDmgTaken - takenBefore;
        int killsDelta = _learnerKills - killsBefore;
        int deathsDelta = _learnerDeaths - deathsBefore;
        int roundsWonDelta = _manhuntRoundsWon - roundsWonBefore;
        int roundsLostDelta = _manhuntRoundsLost - roundsLostBefore;

        reward += killsDelta * 1.50f;
        reward -= deathsDelta * 1.20f;
        reward += dealtDelta * 0.012f;
        reward -= takenDelta * 0.008f;
        reward += roundsWonDelta * 1.50f;
        reward -= roundsLostDelta * 1.00f;

        if (_match.Config.Mode == ArenaModeKind.GunGame && learner.GunGameTier > _learnerPrevTier)
        {
            reward += (learner.GunGameTier - _learnerPrevTier) * 0.35f;
            _learnerPrevTier = learner.GunGameTier;
        }
        else if (_match.Config.Mode == ArenaModeKind.GunGame)
        {
            _learnerPrevTier = learner.GunGameTier;
        }

        // Mode-specific dense shaping
        if (learner.Alive)
        {
            BuildLearnerObs();
            bool hasVisibleEnemy = _obsBuf[44] > 0.5f;

            if (_match.Config.IsManhunt)
            {
                float preyDist = ComputeNearestEnemyDistance(LearnerBotId);
                if (learner.IsManhuntHunter)
                {
                    // Encourage Piggy to close distance on prey
                    float closed = Math.Clamp((_prevNearestPreyDist - preyDist) / 64f, -0.02f, 0.025f);
                    reward += closed * 0.35f;
                    if (hasVisibleEnemy) reward += 0.004f;
                }
                else
                {
                    // Encourage Hunted survivors to stay alive and keep sightlines/distance on Piggy
                    reward += 0.0045f;
                    if (hasVisibleEnemy) reward += 0.003f;
                }
                _prevNearestPreyDist = preyDist;
            }
            else
            {
                if (hasVisibleEnemy)
                {
                    reward += 0.002f;
                    _stallTimer = 0f;
                }
                else
                {
                    float speedSq = learnerNpc.VelX * learnerNpc.VelX + learnerNpc.VelY * learnerNpc.VelY;
                    if (speedSq < 144f) // < 12 px/s
                    {
                        _stallTimer += DecisionDt;
                        if (_stallTimer > 2.5f)
                            reward -= 0.004f;
                    }
                    else
                    {
                        _stallTimer = MathF.Max(0f, _stallTimer - DecisionDt * 2f);
                    }
                }
            }
        }

        // Fast-forward respawn or Manhunt RoundEnd downtime so PPO only steps on live decisions
        int ffGuard = 0;
        while (!_done && (!learner.Alive || _match.Phase == ArenaMatchPhase.RoundEnd) && ffGuard < 400)
        {
            ffGuard++;
            int rw0 = _manhuntRoundsWon;
            int rl0 = _manhuntRoundsLost;
            StepPhysicsSubtick(PhysicsSubDt);
            if (_manhuntRoundsWon > rw0) reward += (_manhuntRoundsWon - rw0) * 1.50f;
            if (_manhuntRoundsLost > rl0) reward -= (_manhuntRoundsLost - rl0) * 1.00f;
            if (learner.Alive && _match.Phase == ArenaMatchPhase.Playing)
            {
                respawned = true;
                _stallTimer = 0f;
                _prevNearestPreyDist = ComputeNearestEnemyDistance(LearnerBotId);
                break;
            }
        }

        if (_done)
        {
            _won = ComputeLearnerWon();
            if (!_match.Config.IsManhunt)
                reward += _won ? 1.25f : -0.40f;
        }

        BuildLearnerObs();
        return new StepResult(reward, _done, respawned, _learnerKills, _learnerDeaths, _learnerDmgDealt, _learnerDmgTaken, _won);
    }

    /// <summary>
    /// Advances a non-external match (evaluation or BC expert demonstration collection) by one 20 Hz step.
    /// </summary>
    public bool StepAutonomous()
    {
        if (_done) return false;
        if (RecordFrameEvents)
        {
            FrameShots.Clear();
            FrameKills.Clear();
        }
        for (int s = 0; s < PhysicsSubSteps && !_done; s++)
            StepPhysicsSubtick(PhysicsSubDt);
        if (_done)
            _won = ComputeLearnerWon();
        return !_done;
    }

    private void StepPhysicsSubtick(float dt)
    {
        _episodeTimeLeft -= dt;
        if (_episodeTimeLeft <= 0f)
        {
            _done = true;
            return;
        }

        _brain.StepAll(dt, _map, _match, Catalog.Bots, Weapons, _botNpcs, _combat);
        _combat.Step(dt, _map, _botNpcs, _dummyPlayer);

        // Mirror CombatSystem events into ArenaMatchState (exact parity with Game1.Arena.cs)
        foreach (var e in _combat.Events)
        {
            if (e.Kind == CombatEventKind.Shot)
            {
                string shooterKey = e.OwnerNpcId is not null
                    ? ArenaCombatant.BotKey(e.OwnerNpcId)
                    : ArenaCombatant.PlayerKey(e.OwnerPlayerId);
                _match.RecordShotForRadar(shooterKey, e.X, e.Y, e.WeaponId);
                if (RecordFrameEvents && e.OwnerNpcId is not null)
                {
                    float ang = _match.FindBot(e.OwnerNpcId)?.AimAngle ?? 0f;
                    FrameShots.Add((e.OwnerNpcId, e.X, e.Y, ang, e.WeaponId));
                }
                continue;
            }

            string attackerKey = e.OwnerNpcId is not null
                ? ArenaCombatant.BotKey(e.OwnerNpcId)
                : (e.OwnerPlayerId >= 0 ? ArenaCombatant.PlayerKey(e.OwnerPlayerId) : "");

            if (e.Kind == CombatEventKind.NpcHit && e.Npc is { IsArenaBot: true } && e.Damage > 0)
            {
                string victimKey = ArenaCombatant.BotKey(e.Npc.Id);
                _match.RecordDamage(attackerKey, victimKey, e.Damage);
                if (string.Equals(e.OwnerNpcId, LearnerBotId, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(e.Npc.Id, LearnerBotId, StringComparison.OrdinalIgnoreCase))
                    _learnerDmgDealt += e.Damage;
                if (string.Equals(e.Npc.Id, LearnerBotId, StringComparison.OrdinalIgnoreCase))
                    _learnerDmgTaken += e.Damage;
            }
            else if (e.Kind == CombatEventKind.NpcKilled && e.Npc is { IsArenaBot: true })
            {
                string victimKey = ArenaCombatant.BotKey(e.Npc.Id);
                bool headshot = e.HitZone == HitZone.Head;
                bool directImpact = e.Critical && Weapons.TryGetValue(e.WeaponId, out var w) && w.IsExplosive;
                _match.RecordKill(attackerKey, victimKey, e.WeaponId, headshot, directImpact);

                if (string.Equals(e.OwnerNpcId, LearnerBotId, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(e.Npc.Id, LearnerBotId, StringComparison.OrdinalIgnoreCase))
                    _learnerKills++;
                if (string.Equals(e.Npc.Id, LearnerBotId, StringComparison.OrdinalIgnoreCase))
                    _learnerDeaths++;
                if (RecordFrameEvents)
                    FrameKills.Add((e.OwnerNpcId ?? "", e.Npc.Id, e.X, e.Y, e.WeaponId));
            }
        }
        _combat.ClearEvents();

        // Pull vitals from NPC bodies into ArenaCombatant
        foreach (var npc in _botNpcs)
        {
            if (_match.FindBot(npc.Id) is { Alive: true } bc)
                ArenaVitalsSync.PullDamage(bc, npc.Health.Current, npc.ArenaArmorHp);
        }

        _match.Step(dt, _map);

        // Push regen back onto NPC bodies
        foreach (var npc in _botNpcs)
        {
            if (_match.FindBot(npc.Id) is not { Alive: true } bc || npc.IsDead)
                continue;
            npc.Health.Heal(ArenaVitalsSync.RegenOwed(bc, npc.Health.Current));
            npc.ArenaArmorHp = bc.ArmorHp;
            ArenaVitalsSync.MarkSynced(bc, npc.Health.Current, npc.ArenaArmorHp);
        }

        // Process ArenaMatchState events
        foreach (var ev in _match.Events)
        {
            switch (ev.Kind)
            {
                case ArenaMatchEventKind.CombatantRespawned:
                    HandleBotRespawn(ev.ActorKey, ev.X, ev.Y);
                    break;
                case ArenaMatchEventKind.MortarImpact:
                {
                    var owner = _match.Find(ev.ActorKey);
                    _combat.ResolveExplosion(
                        ev.X, ev.Y,
                        ArenaStreakSystem.MortarShellBlastRadius,
                        ArenaStreakSystem.MortarShellDamage,
                        selfDamageScale: 0.55f,
                        weaponId: "mortar",
                        ownerPlayerId: owner?.SimId ?? -1,
                        isRemote: false,
                        fromAlly: false,
                        map: _map,
                        npcs: _botNpcs,
                        player: _dummyPlayer,
                        ownerNpcId: owner?.BotId,
                        attackerTeam: (int)(owner?.Team ?? ArenaTeam.None));
                    break;
                }
                case ArenaMatchEventKind.RoundEnded:
                {
                    var learner = _match.FindBot(LearnerBotId);
                    if (learner is not null && _match.Config.IsManhunt)
                    {
                        bool hunterWonRound = ev.Value == (int)ArenaTeam.Bravo;
                        bool learnerWonRound = learner.IsManhuntHunter ? hunterWonRound : !hunterWonRound;
                        if (learnerWonRound) _manhuntRoundsWon++;
                        else _manhuntRoundsLost++;
                    }
                    break;
                }
                case ArenaMatchEventKind.RoundStarted:
                    _brain.Reset();
                    _combat.Reset();
                    break;
                case ArenaMatchEventKind.MatchEnded:
                    _done = true;
                    break;
            }
        }
        _match.ClearEvents();

        if (_match.Phase == ArenaMatchPhase.PostMatch)
            _done = true;
    }

    private void HandleBotRespawn(string key, float x, float y)
    {
        var c = _match.Find(key);
        if (c is null || !c.IsBot) return;
        var npc = FindBotNpc(c.BotId!);
        if (npc is null) return;

        npc.Health.SetMaxAndRevive(c.MaxHealth);
        npc.BodyDamage.Reset();
        npc.X = x - Npc.BodyWidth * 0.5f;
        npc.Y = y - Npc.BodyHeight;
        npc.ArenaArmorHp = c.ArmorHp;
        npc.ArenaWeaponId = _match.ActiveWeaponIdFor(c);
        npc.Path.Clear();
        npc.PathIndex = 0;
    }

    private void BuildLearnerObs()
    {
        var learner = _match.FindBot(LearnerBotId);
        var npc = FindBotNpc(LearnerBotId);
        if (learner is null || npc is null)
        {
            Array.Clear(_obsBuf);
            return;
        }
        _brain.BuildCurrentObs(_map, _match, Catalog.Bots, Weapons, npc, learner, _obsBuf);
    }

    private Npc? FindBotNpc(string botId)
    {
        for (int i = 0; i < _botNpcs.Count; i++)
        {
            if (string.Equals(_botNpcs[i].Id, botId, StringComparison.OrdinalIgnoreCase))
                return _botNpcs[i];
        }
        return null;
    }

    private float ComputeNearestEnemyDistance(string botId)
    {
        var self = _match.FindBot(botId);
        if (self is null) return 0f;
        float best = float.MaxValue;
        foreach (var c in _match.Combatants)
        {
            if (c.Key == self.Key || !c.Alive)
                continue;
            if (_match.Config.HasTeams && c.Team == self.Team)
                continue;
            float dx = c.X - self.X;
            float dy = c.Y - self.Y;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < best) best = d;
        }
        return best == float.MaxValue ? 0f : best;
    }

    private bool ComputeLearnerWon()
    {
        var learner = _match.FindBot(LearnerBotId);
        if (learner is null) return false;

        if (_match.Config.IsManhunt)
        {
            if (_match.Phase == ArenaMatchPhase.PostMatch)
                return _match.WinningTeam == learner.Team;
            return _manhuntRoundsWon > _manhuntRoundsLost ||
                   (_manhuntRoundsWon == _manhuntRoundsLost && (learner.IsManhuntHunter ? _learnerKills >= 2 : learner.Alive));
        }

        if (_match.Config.IsTeamMode)
        {
            if (_match.Phase == ArenaMatchPhase.PostMatch)
                return _match.WinningTeam == learner.Team;
            return learner.Team == ArenaTeam.Alpha
                ? _match.AlphaScore >= _match.BravoScore
                : _match.BravoScore >= _match.AlphaScore;
        }

        if (_match.Config.Mode == ArenaModeKind.GunGame)
        {
            int maxTier = _match.Combatants.Max(c => c.GunGameTier);
            return learner.GunGameTier >= maxTier && learner.Kills >= _match.Combatants.Where(c => c.GunGameTier == maxTier).Max(c => c.Kills);
        }

        // FFA / Flashlight: top kills (tie-break by fewer deaths)
        foreach (var c in _match.Combatants)
        {
            if (c.Key == learner.Key) continue;
            if (c.Kills > learner.Kills) return false;
            if (c.Kills == learner.Kills && c.Deaths < learner.Deaths) return false;
        }
        return learner.Kills > 0;
    }
}
