using OpenSandbox2D.Arena;
using OpenSandbox2D.Combat;
using OpenSandbox2D.Entities;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.World;

namespace OpenSandbox2D.ArenaGym;

/// <summary>
/// Headless, deterministic Arena simulation wrapper used by RL training, imitation-learning data collection
/// and head-to-head evaluation. Mirrors live <c>Game1.Arena.cs</c> physics, CombatSystem ballistics,
/// ArenaMatchState rules, Flashlight vision cones, Manhunt Hunter/Hunted roles, armor absorption,
/// killstreaks, and respawns.
/// <para>One episode is one complete match: it ends when the match ends under the game's own rules
/// (score limit, time limit or Manhunt rounds), which is a true terminal state. A safety budget of
/// simulated time cuts runaway episodes; that cut is reported as a truncation, not a terminal.</para>
/// </summary>
public sealed class ArenaHeadlessSim
{
    public const string LearnerBotId = "arena_bot_1";
    public const float DecisionDt = 0.10f;     // 10 Hz policy step (layout-2 policies)
    public const float PhysicsSubDt = 0.025f;  // 40 Hz physics/combat substeps
    public const int PhysicsSubSteps = 4;

    // Reward (per event, or per second for the dense terms so they do not depend on the decision rate)
    public const float KillReward = 1.50f;
    /// <summary>Dying already costs the respawn time; a large extra penalty taught the bot to play safe instead of to win.</summary>
    public const float DeathPenalty = 0.60f;
    public const float DamageDealtReward = 0.012f;
    public const float DamageTakenPenalty = 0.008f;
    public const float RoundWonReward = 1.50f;
    public const float RoundLostPenalty = 1.00f;
    public const float EnemyInViewPerSecond = 0.04f;
    public const float IdlePenaltyPerSecond = 0.08f;
    public const float HuntedAlivePerSecond = 0.09f;
    public const float ManhuntViewPerSecond = 0.06f;

    /// <summary>Size of the critic-only privileged state vector (see <see cref="BuildPrivileged"/>).</summary>
    public const int PrivDim = 72;
    private const int PrivOtherSlots = 7;
    private const int PrivOtherStride = 8;
    private const int PrivOtherOffset = 12;

    public readonly ArenaCatalog Catalog;
    public readonly IReadOnlyDictionary<string, Weapon> Weapons;
    public readonly CombatConfig CombatCfg;
    public readonly TileMap[] Maps;
    public readonly string[] AllTrainableWeapons;
    private readonly NavGrid[] _navs;

    private ArenaMatchState _match = null!;
    private TileMap _map = null!;
    private CombatSystem _combat = null!;
    private ArenaBotBrain _brain = null!;
    private ArenaBotBrain? _expertBrain;
    private int _mapIdx;
    private readonly List<Npc> _botNpcs = new();
    private readonly Player _dummyPlayer = new(-99, -9999f, -9999f);
    private readonly float[] _obsBuf = new float[ArenaNeuralPolicy.ObsDim];
    private readonly float[] _privBuf = new float[PrivDim];
    private readonly List<ArenaCombatant> _privOthers = new();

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
    private bool _terminated;
    private bool _truncated;
    private bool _won;
    private float _outcome;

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
    /// <summary>The match ended under the game's rules (score, time or rounds).</summary>
    public bool IsTerminated => _terminated;
    /// <summary>The episode was cut by the simulated-time safety budget before the match ended.</summary>
    public bool IsTruncated => _truncated;
    public bool LearnerWon => _won;
    /// <summary>Learner result once done: 1 win, 0.5 draw, 0 loss (from the standings at the end).</summary>
    public float LearnerOutcome => _outcome;

    /// <summary>When set at <see cref="Reset"/>, every observation comes with a scripted Veteran expert label.</summary>
    public bool ExpertLabelsEnabled => _expertBrain is not null;
    public ArenaNeuralAction ExpertAction { get; private set; }
    public bool ExpertValid { get; private set; }

    public readonly record struct StepResult(
        float Reward,
        bool Terminated,
        bool Truncated,
        bool Respawned,
        int Kills,
        int Deaths,
        float DmgDealt,
        float DmgTaken,
        bool Won)
    {
        public bool Done => Terminated || Truncated;
    }

    public ArenaHeadlessSim(string repoRoot)
    {
        var dataDir = Path.Combine(repoRoot, "content", "data");
        var mapsDir = Path.Combine(repoRoot, "content", "maps");
        Catalog = ArenaCatalog.LoadFromDataDir(dataDir);
        Weapons = WeaponCatalog.LoadFromFile(Path.Combine(dataDir, "weapons.json"));
        CombatCfg = CombatConfig.LoadFromFile(Path.Combine(dataDir, "combat.json"));

        // Real prop hitboxes, as the game loads them: without the definitions every prop is a 16-px stub and
        // cover, sight and bullets would differ from the game.
        var propDefs = PropAtlas.LoadDefMap(Path.Combine(repoRoot, "content", "props"));
        Maps = new TileMap[Catalog.Maps.Count];
        for (int i = 0; i < Catalog.Maps.Count; i++)
            Maps[i] = MapLoader.LoadFromFile(Path.Combine(mapsDir, Catalog.Maps[i].Id + ".json"), propDefs);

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

        _navs = new NavGrid[Maps.Length];
        for (int i = 0; i < Maps.Length; i++)
            _navs[i] = new NavGrid(Maps[i]);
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
    /// <paramref name="matchSeconds"/> is the match time limit (the game clamps it to 60..900; in Manhunt it is
    /// the per-round limit). With <paramref name="expertLabels"/>, every observation of the learner comes with
    /// the action a scripted Veteran would take in its place (<see cref="ExpertAction"/>).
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
        int matchSeconds = 60,
        int forcedWeaponIdx = -1,
        float neuralTemp = 0.40f,
        bool expertLabels = false)
    {
        mapIdx = ((mapIdx % Maps.Length) + Maps.Length) % Maps.Length;
        _mapIdx = mapIdx;
        _map = Maps[mapIdx];
        string mapId = Catalog.Maps[mapIdx].Id;

        botCount = Math.Clamp(botCount, 2, 8);
        if (mode == ArenaModeKind.TeamDeathmatch && botCount % 2 != 0)
            botCount = Math.Min(8, botCount + 1);
        // Manhunt is trained one hunter against one hunted: the round is then decided by play, not by numbers.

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
            TimeLimitSeconds: matchSeconds,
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

        _brain.AttachBotBodies(_botNpcs);
        _expertBrain = expertLabels ? new ArenaBotBrain(seed: seed * 29 + 11) : null;
        ExpertValid = false;

        if (externalLearner)
        {
            _brain.ExternalBotIds.Add(LearnerBotId);
            _brain.PerBotDifficulty[LearnerBotId] = BotDifficulty.Neural;
            _brain.ExternalActionProvider = _ => _pendingLearnerAction;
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

        // Safety budget only: a match normally ends long before this (Manhunt can need three rounds).
        float limit = _match.Config.TimeLimitSeconds;
        _episodeTimeLeft = (_match.Config.IsManhunt ? 3f * (limit + 8f) : limit) + 30f;
        _stallTimer = 0f;
        _learnerKills = 0;
        _learnerDeaths = 0;
        _learnerPrevTier = 0;
        _learnerDmgDealt = 0f;
        _learnerDmgTaken = 0f;
        _manhuntRoundsWon = 0;
        _manhuntRoundsLost = 0;
        _done = false;
        _terminated = false;
        _truncated = false;
        _won = false;
        _outcome = 0f;
        FrameShots.Clear();
        FrameKills.Clear();
        _prevNearestPreyDist = ComputeNearestEnemyDistance(LearnerBotId);

        BuildLearnerObs(withExpertLabel: true);
        return _obsBuf;
    }

    public ReadOnlySpan<float> CurrentObs => _obsBuf;

    /// <summary>Critic-only privileged state for the current decision (see <see cref="BuildPrivileged"/>).</summary>
    public ReadOnlySpan<float> CurrentPrivileged => _privBuf;

    /// <summary>
    /// Advances the match by one 10 Hz decision tick (<see cref="DecisionDt"/>) for the externally
    /// controlled learner bot. Automatically fast-forwards respawn/round-end downtime so RL never
    /// wastes rollout steps while dead.
    /// </summary>
    public StepResult StepExternal(ArenaNeuralAction action)
    {
        if (_done)
            return new StepResult(0f, _terminated, _truncated, false, _learnerKills, _learnerDeaths, _learnerDmgDealt, _learnerDmgTaken, _won);

        _pendingLearnerAction = action;
        float reward = 0f;
        bool respawned = false;

        var learner = _match.FindBot(LearnerBotId);
        var learnerNpc = FindBotNpc(LearnerBotId);
        if (learner is null || learnerNpc is null)
        {
            _done = true;
            _truncated = true;
            return new StepResult(0f, false, true, false, _learnerKills, _learnerDeaths, _learnerDmgDealt, _learnerDmgTaken, false);
        }

        int killsBefore = _learnerKills;
        int deathsBefore = _learnerDeaths;
        float dealtBefore = _learnerDmgDealt;
        float takenBefore = _learnerDmgTaken;
        int roundsWonBefore = _manhuntRoundsWon;
        int roundsLostBefore = _manhuntRoundsLost;

        // Run one decision step (4 x 0.025 s physics substeps)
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

        reward += killsDelta * KillReward;
        reward -= deathsDelta * DeathPenalty;
        reward += dealtDelta * DamageDealtReward;
        reward -= takenDelta * DamageTakenPenalty;
        reward += roundsWonDelta * RoundWonReward;
        reward -= roundsLostDelta * RoundLostPenalty;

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
            BuildLearnerObs(withExpertLabel: false);
            bool hasVisibleEnemy = _obsBuf[ArenaNeuralObsV2.Slot0VisibleIndex] > 0.5f;

            if (_match.Config.IsManhunt)
            {
                float preyDist = ComputeNearestEnemyDistance(LearnerBotId);
                if (learner.IsManhuntHunter)
                {
                    // Encourage Piggy to close distance on prey
                    float closed = Math.Clamp((_prevNearestPreyDist - preyDist) / 64f, -0.04f, 0.05f);
                    reward += closed * 0.35f;
                    if (hasVisibleEnemy) reward += ManhuntViewPerSecond * DecisionDt;
                }
                else
                {
                    // Encourage Hunted survivors to stay alive and keep sightlines/distance on Piggy
                    reward += HuntedAlivePerSecond * DecisionDt;
                    if (hasVisibleEnemy) reward += ManhuntViewPerSecond * DecisionDt;
                }
                _prevNearestPreyDist = preyDist;
            }
            else
            {
                if (hasVisibleEnemy)
                {
                    reward += EnemyInViewPerSecond * DecisionDt;
                    _stallTimer = 0f;
                }
                else
                {
                    float speedSq = learnerNpc.VelX * learnerNpc.VelX + learnerNpc.VelY * learnerNpc.VelY;
                    if (speedSq < 144f) // < 12 px/s
                    {
                        _stallTimer += DecisionDt;
                        if (_stallTimer > 2.5f)
                            reward -= IdlePenaltyPerSecond * DecisionDt;
                    }
                    else
                    {
                        _stallTimer = MathF.Max(0f, _stallTimer - DecisionDt * 2f);
                    }
                }
            }
        }

        // Fast-forward respawn and Manhunt round-end/warmup downtime so PPO only steps on live decisions.
        // A Manhunt casualty stays dead until the next round, so the budget covers a whole round.
        int ffGuard = 0;
        int ffBudget = (int)((_match.Config.TimeLimitSeconds + 10f) / PhysicsSubDt);
        while (!_done && (!learner.Alive || _match.Phase is ArenaMatchPhase.RoundEnd or ArenaMatchPhase.Warmup) && ffGuard < ffBudget)
        {
            ffGuard++;
            int rw0 = _manhuntRoundsWon;
            int rl0 = _manhuntRoundsLost;
            StepPhysicsSubtick(PhysicsSubDt);
            if (_manhuntRoundsWon > rw0) reward += (_manhuntRoundsWon - rw0) * RoundWonReward;
            if (_manhuntRoundsLost > rl0) reward -= (_manhuntRoundsLost - rl0) * RoundLostPenalty;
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
            FinishEpisode();
            // Match outcome bonus only when the match really ended; a truncated episode is bootstrapped instead.
            if (_terminated && !_match.Config.IsManhunt)
                reward += _outcome >= 1f ? 1.25f : _outcome > 0f ? 0f : -0.40f;
        }

        BuildLearnerObs(withExpertLabel: true);
        return new StepResult(reward, _terminated, _truncated, respawned, _learnerKills, _learnerDeaths, _learnerDmgDealt, _learnerDmgTaken, _won);
    }

    /// <summary>
    /// Advances a non-external match (evaluation or BC expert demonstration collection) by one <see cref="DecisionDt"/>.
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
            FinishEpisode();
        return !_done;
    }

    private void FinishEpisode()
    {
        var learner = _match.FindBot(LearnerBotId);
        _outcome = learner is null ? 0f : SideOutcome(c => c.Key == learner.Key);
        _won = _outcome >= 1f;
    }

    private void StepPhysicsSubtick(float dt)
    {
        _episodeTimeLeft -= dt;
        if (_episodeTimeLeft <= 0f)
        {
            _done = true;
            _truncated = true;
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

                // The killing hit arrives as NpcKilled (not NpcHit); its damage still counts for the learner.
                if (e.Damage > 0)
                {
                    if (string.Equals(e.OwnerNpcId, LearnerBotId, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(e.Npc.Id, LearnerBotId, StringComparison.OrdinalIgnoreCase))
                        _learnerDmgDealt += e.Damage;
                    if (string.Equals(e.Npc.Id, LearnerBotId, StringComparison.OrdinalIgnoreCase))
                        _learnerDmgTaken += e.Damage;
                }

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
                    _brain.ResetForNewRound();
                    _expertBrain?.Reset();
                    _combat.Reset();
                    break;
                case ArenaMatchEventKind.MatchEnded:
                    _done = true;
                    _terminated = true;
                    break;
            }
        }
        _match.ClearEvents();

        if (_match.Phase == ArenaMatchPhase.PostMatch)
        {
            _done = true;
            _terminated = true;
        }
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

    private void BuildLearnerObs(bool withExpertLabel)
    {
        var learner = _match.FindBot(LearnerBotId);
        var npc = FindBotNpc(LearnerBotId);
        if (withExpertLabel)
            ExpertValid = false;
        if (learner is null || npc is null)
        {
            Array.Clear(_obsBuf);
            Array.Clear(_privBuf);
            return;
        }
        bool alive = _brain.BuildCurrentObs(_map, _match, Catalog.Bots, Weapons, npc, learner, _obsBuf, PhysicsSubDt);
        if (!withExpertLabel)
            return;

        BuildPrivileged();
        if (_expertBrain is not null && alive && !_done)
        {
            ExpertValid = _expertBrain.TryLabelExpertAction(
                DecisionDt, _map, _match, Catalog.Bots, Weapons, npc, learner, _botNpcs, _brain,
                BotDifficulty.Veteran, out var label);
            ExpertAction = label;
        }
    }

    /// <summary>
    /// Critic-only privileged state: global information the deployed policy never sees. Layout:
    /// [0] time left in the match (or Manhunt round) as a fraction of the limit;
    /// [1..3] own score, best rival score, and their difference, each over the score scale
    ///   (kills in FFA/Flashlight, team score in TDM, ladder tier in Gun Game, rounds in Manhunt);
    /// [4..11] learner alive, health, armor, kills/15, deaths/15, ready killstreaks/3, primary weapon active, spawn protection;
    /// [12..67] up to 7 other combatants sorted alive-first then by distance, 8 floats each:
    ///   present, enemy, alive, dx/400, dy/400, health fraction, clear line of sight to the learner,
    ///   weapon class (index+1)/6;
    /// [68..71] learner is the Manhunt hunter, team mode, Gun Game, blackout darkness.
    /// </summary>
    private void BuildPrivileged()
    {
        var p = _privBuf;
        Array.Clear(p);
        var learner = _match.FindBot(LearnerBotId);
        if (learner is null)
            return;

        var cfg = _match.Config;
        p[0] = Math.Clamp(_match.TimeRemaining / MathF.Max(1f, cfg.TimeLimitSeconds), 0f, 1f);

        float own, rival, scale;
        if (cfg.HasTeams)
        {
            bool alpha = learner.Team == ArenaTeam.Alpha;
            own = alpha ? _match.AlphaScore : _match.BravoScore;
            rival = alpha ? _match.BravoScore : _match.AlphaScore;
            scale = cfg.IsManhunt ? ArenaMatchConfig.ManhuntRoundsToWin : MathF.Max(1f, cfg.ScoreLimit);
        }
        else
        {
            bool gunGame = cfg.Mode == ArenaModeKind.GunGame;
            own = gunGame ? learner.GunGameTier : learner.Kills;
            rival = 0f;
            foreach (var c in _match.Combatants)
                if (c.Key != learner.Key)
                    rival = MathF.Max(rival, gunGame ? c.GunGameTier : c.Kills);
            scale = gunGame ? MathF.Max(1f, Catalog.GunGameLadder.Count) : MathF.Max(1f, cfg.ScoreLimit);
        }
        p[1] = Math.Clamp(own / scale, 0f, 1.5f);
        p[2] = Math.Clamp(rival / scale, 0f, 1.5f);
        p[3] = Math.Clamp((own - rival) / scale, -1f, 1f);

        p[4] = learner.Alive ? 1f : 0f;
        p[5] = learner.MaxHealth > 0 ? Math.Clamp((float)learner.Health / learner.MaxHealth, 0f, 1f) : 0f;
        p[6] = Math.Clamp(learner.ArmorHp / 100f, 0f, 1f);
        p[7] = Math.Clamp(learner.Kills / 15f, 0f, 2f);
        p[8] = Math.Clamp(learner.Deaths / 15f, 0f, 2f);
        p[9] = ((learner.UavReady ? 1 : 0) + (learner.FlakReady ? 1 : 0) + (learner.MortarReady ? 1 : 0)) / 3f;
        p[10] = learner.ActivePrimary ? 1f : 0f;
        p[11] = learner.SpawnProtection > 0f ? 1f : 0f;

        float lx = learner.X, ly = learner.Y;
        _privOthers.Clear();
        foreach (var c in _match.Combatants)
            if (c.Key != learner.Key)
                _privOthers.Add(c);
        _privOthers.Sort((a, b) =>
        {
            if (a.Alive != b.Alive) return a.Alive ? -1 : 1;
            float da = (a.X - lx) * (a.X - lx) + (a.Y - ly) * (a.Y - ly);
            float db = (b.X - lx) * (b.X - lx) + (b.Y - ly) * (b.Y - ly);
            return da.CompareTo(db);
        });

        var nav = _navs[_mapIdx];
        int n = Math.Min(PrivOtherSlots, _privOthers.Count);
        for (int k = 0; k < n; k++)
        {
            var c = _privOthers[k];
            int b = PrivOtherOffset + k * PrivOtherStride;
            bool enemy = !cfg.HasTeams || c.Team != learner.Team;
            p[b] = 1f;
            p[b + 1] = enemy ? 1f : 0f;
            p[b + 2] = c.Alive ? 1f : 0f;
            p[b + 3] = Math.Clamp((c.X - lx) / 400f, -2f, 2f);
            p[b + 4] = Math.Clamp((c.Y - ly) / 400f, -2f, 2f);
            p[b + 5] = c.MaxHealth > 0 ? Math.Clamp((float)c.Health / c.MaxHealth, 0f, 1f) : 0f;
            p[b + 6] = c.Alive && learner.Alive && nav.HasClearSight(lx, ly, c.X, c.Y) ? 1f : 0f;
            Weapons.TryGetValue(_match.ActiveWeaponIdFor(c), out var w);
            p[b + 7] = (ArenaNeuralObs.WeaponClassIndex(w) + 1) / (float)ArenaNeuralObs.WeaponClassCount;
        }

        p[68] = learner.IsManhuntHunter ? 1f : 0f;
        p[69] = cfg.IsTeamMode ? 1f : 0f;
        p[70] = cfg.Mode == ArenaModeKind.GunGame ? 1f : 0f;
        p[71] = cfg.UsesBlackoutDarkness ? 1f : 0f;
    }

    /// <summary>
    /// Result for one side of the match from the current standings: 1 win, 0.5 draw, 0 loss.
    /// Team modes compare team scores (Manhunt: rounds); the side is the team of its first member.
    /// Other modes compare the best member of each side by (Gun Game tier, kills, fewest deaths).
    /// </summary>
    public float SideOutcome(Func<ArenaCombatant, bool> isSideA)
    {
        var cfg = _match.Config;
        if (cfg.HasTeams)
        {
            var member = _match.Combatants.FirstOrDefault(isSideA);
            if (member is null) return 0f;
            int own = member.Team == ArenaTeam.Alpha ? _match.AlphaScore : _match.BravoScore;
            int rival = member.Team == ArenaTeam.Alpha ? _match.BravoScore : _match.AlphaScore;
            return own > rival ? 1f : own == rival ? 0.5f : 0f;
        }

        bool gunGame = cfg.Mode == ArenaModeKind.GunGame;
        (int, int, int)? bestA = null, bestB = null;
        foreach (var c in _match.Combatants)
        {
            var key = (gunGame ? c.GunGameTier : 0, c.Kills, -c.Deaths);
            if (isSideA(c))
                bestA = bestA is null || key.CompareTo(bestA.Value) > 0 ? key : bestA;
            else
                bestB = bestB is null || key.CompareTo(bestB.Value) > 0 ? key : bestB;
        }
        if (bestA is null) return 0f;
        if (bestB is null) return 1f;
        int cmp = bestA.Value.CompareTo(bestB.Value);
        return cmp > 0 ? 1f : cmp == 0 ? 0.5f : 0f;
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
}
