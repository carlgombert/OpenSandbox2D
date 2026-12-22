using OpenSandbox2D.Combat;
using OpenSandbox2D.Combat.Melee;
using OpenSandbox2D.NpcAi;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Entities;

public sealed class Npc
{
    public const float BodyWidth = 12f;
    public const float BodyHeight = 16f;
    public const int DefaultMaxHealth = 60;

    public string Id { get; }
    public string NameRu { get; }
    public string NameEn { get; }
    public string MapId { get; set; }
    public string HomeMapId { get; }
    public int HomeTileX { get; }
    public int HomeTileY { get; }
    public string DialogueId { get; }
    public string ColorKey { get; }
    public string SpriteId { get; }
    public string PortraitStem { get; }
    public PanicKind Panic { get; }
    public NpcTier Tier { get; }
    public bool IsBackground => Tier == NpcTier.Background;
    /// <summary>True for dynamically dispatched Militsiya officers.</summary>
    public bool IsPolice { get; init; }
    /// <summary>True for dynamically spawned NPCs not originating from npcs.json.</summary>
    public bool IsDynamic { get; init; }
    /// <summary>True for hostile mission enemies (e.g. armed fish people in #PROTECTPETER); excluded from police crime reporting.</summary>
    public bool IsMissionEnemy { get; init; }
    /// <summary>True for friendly mission VIP/escort NPCs (e.g. Peter during #PROTECTPETER): immune to player fire, vulnerable to enemies.</summary>
    public bool IsMissionAlly { get; init; }
    /// <summary>Arena team id: -1 = overworld NPC, 0 = FFA bot, 1 = Alpha, 2 = Bravo.</summary>
    public int ArenaTeam { get; set; } = -1;
    public bool IsArenaBot => ArenaTeam >= 0;
    /// <summary>Active weapon id held by an Arena bot (for rendering and LAN sync).</summary>
    public string? ArenaWeaponId { get; set; }
    /// <summary>Absorptive armor shield HP for Arena bots (Ballistic Plate / Heavy Flak Vest).</summary>
    public int ArenaArmorHp { get; set; }
    /// <summary>Optional explicit world aim point for held gun rendering (overrides aiming at the player).</summary>
    public float? AimTargetX { get; set; }
    public float? AimTargetY { get; set; }
    /// <summary>When true, alerted fighting NPCs keep their sidearm holstered (e.g. non-lethal Star-1 arrest).</summary>
    public bool WeaponHolstered { get; set; }
    /// <summary>True for debug-spawned sparring partners (fights unarmed, does not report crimes).</summary>
    public bool IsSparring { get; init; }
    /// <summary>Fighting style when engaged in unarmed melee.</summary>
    public MeleeAiRole MeleeRole { get; set; } = MeleeAiRole.Brawler;
    /// <summary>True while this NPC is choosing unarmed melee over firearms (bar brawls, sparring, retaliation).</summary>
    public bool FightingUnarmed { get; set; }
    /// <summary>A story stand-in (an encounter friend) has this person's place for now: they are not drawn and their AI waits.</summary>
    public bool OffStage { get; set; }
    /// <summary>Seconds left lying flat from a heavy blunt impact (0 = standing).</summary>
    public float KnockdownTimer { get; set; }
    /// <summary>Currently lifted or mid-flight in the throwing system (hidden from normal body/corpse drawing and AI).</summary>
    public bool BeingCarried { get; set; }
    /// <summary>Whether this NPC's body can currently be picked up and thrown (dead, unconscious, or knocked flat).</summary>
    public bool IsCarryableBody => !OffStage && !BeingCarried && !IsArenaBot && (IsDead || IsUnconscious || KnockdownTimer > 0f);
    /// <summary>True while lying flat on the ground alive (unconscious or knocked down).</summary>
    public bool IsProneAlive => !IsDead && !BeingCarried && (IsUnconscious || KnockdownTimer > 0f);
    /// <summary>Torso body-armor damage mitigation (0..0.75), bypassed by headshots and high-penetration rounds.</summary>
    public float Armor { get; init; }
    public Health Health { get; }
    /// <summary>Non-lethal consciousness and daze state, separate from lethal health.</summary>
    public Consciousness Consciousness { get; } = new();
    /// <summary>True while knocked out cold (non-lethal). Exposed for melee and carry/throw systems.</summary>
    public bool IsUnconscious => Consciousness.IsUnconscious;
    /// <summary>True while melee owns this NPC's body (down, airborne, held, staggered, getting up, or mid-move).</summary>
    public bool MeleeMovementLocked { get; set; }
    /// <summary>Anatomical wounds, severed limbs/head, bleeding, and mobility impairment.</summary>
    public BodyDamageState BodyDamage { get; } = new();
    public float X { get; set; }
    public float Y { get; set; }
    /// <summary>Current velocity in px/s for gradual start/stop easing (mirrors Player).</summary>
    public float VelX { get; set; }
    public float VelY { get; set; }
    /// <summary>True once a movement or braking step has run for this NPC during the current AI tick.</summary>
    internal bool SteppedThisTick { get; set; }
    public bool Alerted { get; set; }
    public float FightCooldown { get; set; }
    public Facing Facing { get; set; } = Facing.South;
    public int AnimFrame { get; set; }
    public bool IsMoving { get; set; }
    public float AnimTime { get; set; }
    /// <summary>How the body is drawn this frame (run, idle breathing, flinch, gait); ticked once a frame by the world.</summary>
    public BodyAnimator Anim { get; }
    /// <summary>Drawn seated until cleared.</summary>
    public bool IsSeated { get; set; }

    /// <summary>Animation input for this frame. Speed decides walk or run.</summary>
    public BodyAnimInput AnimInput => new(
        X, Y, Facing, IsMoving, null, BodyDamage.Gait, Aiming: false, Seated: IsSeated && !IsMoving);

    /// <summary>Lying in a bed asleep. X/Y are then on the mattress (see NpcAi.BedRest).</summary>
    public bool InBed { get; set; }
    /// <summary>Where the NPC stood before climbing into bed; they get out here.</summary>
    public float BedsideX { get; set; }
    public float BedsideY { get; set; }

    /// <summary>The tile the NPC counts as standing on for its schedule: the bedside while in bed.</summary>
    public int RestTileX(int tileSize) => InBed ? (int)((BedsideX + BodyWidth / 2f) / tileSize) : TileX(tileSize);
    public int RestTileY(int tileSize) => InBed ? (int)((BedsideY + BodyHeight / 2f) / tileSize) : TileY(tileSize);

    public NpcMode Mode { get; set; } = NpcMode.Schedule;
    public NpcActivity Activity { get; set; } = NpcActivity.Idle;
    public string SchedulePlaceId { get; set; } = "";
    public float CalmTimer { get; set; }
    public float WanderCooldown { get; set; }
    public bool NeedsRepath { get; set; } = true;
    public int StuckFrames { get; set; }
    public int PathIndex { get; set; }
    public List<(int X, int Y)> Path { get; } = new();
    public IReadOnlyDictionary<string, NpcPlace> Places { get; }
    public IReadOnlyList<ScheduleBlock> Schedule { get; }
    public PerceptionProfile? PerceptionConfig { get; }
    public CombatProfile? CombatConfig { get; }

    public bool IsDead => Health.IsDead;
    public bool CanTalk => !IsDead && !IsUnconscious && KnockdownTimer <= 0f && !BeingCarried && !IsBackground && !IsDynamic && !string.IsNullOrWhiteSpace(DialogueId);
    /// <summary>Only random non-talkable NPCs, dynamic officers, and mission combatants/VIPs can be killed in Story mode.</summary>
    public bool CanBeKilled => IsDynamic || IsBackground || IsMissionEnemy || IsMissionAlly || IsArenaBot || string.IsNullOrWhiteSpace(DialogueId);
    /// <summary>Named talkable cast character (protected in Story mode; killable with respawn in Free Play).</summary>
    public bool IsCastCharacter => !CanBeKilled;

    public Npc(
        string id,
        string nameRu,
        string nameEn,
        string mapId,
        int tileX,
        int tileY,
        int tileSize,
        string dialogueId,
        string colorKey,
        PanicKind panic = PanicKind.Ignore,
        bool isBackground = false,
        int maxHealth = DefaultMaxHealth,
        string? spriteId = null,
        string? portraitStem = null,
        NpcTier tier = NpcTier.Regular,
        IReadOnlyDictionary<string, NpcPlace>? places = null,
        IReadOnlyList<ScheduleBlock>? schedule = null,
        PerceptionProfile? perceptionConfig = null,
        CombatProfile? combatConfig = null)
    {
        Id = id;
        NameRu = nameRu;
        NameEn = nameEn;
        MapId = mapId;
        HomeMapId = mapId;
        HomeTileX = tileX;
        HomeTileY = tileY;
        DialogueId = dialogueId;
        ColorKey = colorKey;
        SpriteId = string.IsNullOrWhiteSpace(spriteId) ? "civilian_a" : spriteId;
        PortraitStem = portraitStem?.Trim() ?? "";
        Panic = panic;
        Tier = isBackground ? NpcTier.Background : tier;
        Health = new Health(maxHealth);
        Health.Revived += BodyDamage.Reset;
        Health.Revived += Consciousness.Reset;
        Health.Revived += () => MeleeMovementLocked = false;
        Anim = new BodyAnimator((int)(StableHash.Of(id) & 0xffff));
        Health.Revived += Anim.GetUp;
        X = tileX * tileSize + (tileSize - BodyWidth) / 2f;
        Y = tileY * tileSize + (tileSize - BodyHeight) / 2f;
        Places = places ?? new Dictionary<string, NpcPlace>(StringComparer.OrdinalIgnoreCase);
        Schedule = schedule ?? Array.Empty<ScheduleBlock>();
        PerceptionConfig = perceptionConfig;
        CombatConfig = combatConfig;
    }

    public int TileX(int tileSize) => (int)((X + BodyWidth / 2f) / tileSize);
    public int TileY(int tileSize) => (int)((Y + BodyHeight / 2f) / tileSize);

    /// <summary>Clears carried momentum (teleports, door transitions, death, bed).</summary>
    public void ResetVelocity()
    {
        VelX = 0f;
        VelY = 0f;
    }

    public bool IsAdjacentTo(int playerTileX, int playerTileY, int tileSize)
    {
        if (!CanTalk)
            return false;
        var dx = Math.Abs(playerTileX - TileX(tileSize));
        var dy = Math.Abs(playerTileY - TileY(tileSize));
        return dx + dy == 1 || (dx == 0 && dy == 0);
    }
}
