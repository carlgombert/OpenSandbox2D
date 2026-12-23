using System.Text.Json;

namespace OpenSandbox2D.Police;

/// <summary>One wanted-star tier (1..5), loaded from <c>content/data/police.json</c>. Pure C#.</summary>
public sealed class StarTierConfig
{
    public int Star { get; init; }
    public string TitleEn { get; init; } = "WANTED";
    public float HeatThreshold { get; init; }
    public int MaxActiveOfficers { get; init; } = 2;
    public float ReinforceIntervalSeconds { get; init; } = 10f;
    public float SearchDurationSeconds { get; init; } = 20f;
    public int FineAmount { get; init; } = 25;
    public bool LethalByDefault { get; init; }
    public bool FollowThroughDoors { get; init; }
    public IReadOnlyList<string> SpawnMix { get; init; } = ["patrol"];
}

/// <summary>Heat values and witness rules for crimes.</summary>
public sealed class CrimeHeatConfig
{
    public float PublicGunshot { get; init; } = 20f;
    public float Brandishing { get; init; } = 20f;
    public float AssaultCivilian { get; init; } = 28f;
    public float MurderCivilian { get; init; } = 60f;
    public float AssaultOfficer { get; init; } = 45f;
    public float MurderOfficer { get; init; } = 85f;
    public float ResistingArrest { get; init; } = 28f;
    public float Brawl { get; init; } = 16f;
    public float BrawlOfficer { get; init; } = 32f;
    /// <summary>Minimum seconds between repeated gunshot heat ticks from rapid-fire weapons.</summary>
    public float GunshotHeatCooldown { get; init; } = 1.6f;
    /// <summary>Seconds a civilian takes to call the militia after witnessing a crime.</summary>
    public float WitnessReportSeconds { get; init; } = 2.4f;
    /// <summary>Radius in pixels within which civilians can witness/hear a crime for reporting.</summary>
    public float WitnessRange { get; init; } = 175f;
    /// <summary>Radius in pixels within which an officer immediately detects gunfire.</summary>
    public float OfficerHearingRange { get; init; } = 220f;

    public float HeatFor(CrimeKind kind) => kind switch
    {
        CrimeKind.PublicGunshot => PublicGunshot,
        CrimeKind.Brandishing => Brandishing,
        CrimeKind.AssaultCivilian => AssaultCivilian,
        CrimeKind.MurderCivilian => MurderCivilian,
        CrimeKind.AssaultOfficer => AssaultOfficer,
        CrimeKind.MurderOfficer => MurderOfficer,
        CrimeKind.ResistingArrest => ResistingArrest,
        CrimeKind.Brawl => Brawl,
        CrimeKind.BrawlOfficer => BrawlOfficer,
        _ => 0f
    };
}

/// <summary>Visual and combat stats for one police officer archetype.</summary>
public sealed class OfficerArchetypeDef
{
    public string Id { get; init; } = "patrol";
    public string NameEn { get; init; } = "Militia Patrolman";
    public string SpriteId { get; init; } = "militia_patrol";
    public string ColorKey { get; init; } = "slateblue";
    public string WeaponId { get; init; } = "militia_pistol";
    public int MaxHealth { get; init; } = 75;
    /// <summary>Torso body-armor mitigation (0..0.75).</summary>
    public float Armor { get; init; }
    public float SightRange { get; init; } = 185f;
    public float SightFovDeg { get; init; } = 150f;
    public float PreferredRangeMin { get; init; } = 44f;
    public float PreferredRangeMax { get; init; } = 138f;
    public float TelegraphSeconds { get; init; } = 0.28f;
    public float FireInterval { get; init; } = 0.72f;
    public int BurstMagSize { get; init; } = 6;
    public float ReloadSeconds { get; init; } = 1.45f;
    public bool SirenLights { get; init; }
    /// <summary>
    /// Driven in combat by the arena neural policy (<see cref="MilitiaNeuralController"/>) instead of the scripted
    /// tactics. Falls back to the scripted tactics when no policy is loaded.
    /// </summary>
    public bool Neural { get; init; }
}

/// <summary>Release location after being detained or surrendered in a region.</summary>
public sealed class ReleaseSpotDef
{
    public string MapId { get; init; } = "town_center";
    public int TileX { get; init; } = 102;
    public int TileY { get; init; } = 38;
    public string PlaceNameEn { get; init; } = "Administration steps";
}

/// <summary>All data-driven wanted and police rules (<c>content/data/police.json</c>). Pure C#.</summary>
public sealed class PoliceConfig
{
    public const int MaxStars = 5;

    public IReadOnlyList<StarTierConfig> Tiers { get; init; } = Array.Empty<StarTierConfig>();
    public CrimeHeatConfig Crimes { get; init; } = new();
    public IReadOnlyDictionary<string, OfficerArchetypeDef> Archetypes { get; init; } =
        new Dictionary<string, OfficerArchetypeDef>(StringComparer.OrdinalIgnoreCase);
    /// <summary>Permanent NPC ids in npcs.json who count as law enforcement on duty.</summary>
    public IReadOnlySet<string> ExistingOfficers { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    /// <summary>Maps where dynamic police cannot dispatch (cutscene sets, etc.).</summary>
    public IReadOnlyList<string> ExemptMapPrefixes { get; init; } = ["set_"];

    public float ArrestRadius { get; init; } = 34f;
    public float SurrenderRadius { get; init; } = 108f;
    public float ArrestHoldSeconds { get; init; } = 1.65f;
    public float ArrestDecayRate { get; init; } = 1.2f;
    public float DoorBreachDelaySeconds { get; init; } = 2.1f;
    public float DoorSightMemorySeconds { get; init; } = 3.5f;
    public float StandDownDespawnSeconds { get; init; } = 12f;
    public float DisguiseEvadeReduction { get; init; } = 0.6f;
    public int MaxSurrenderStars { get; init; } = 2;
    public float HospitalFeeRatio { get; init; } = 0.1f;
    public int MaxHospitalFee { get; init; } = 50;

    public ReleaseSpotDef DefaultRelease { get; init; } = new();
    public ReleaseSpotDef MoscowRelease { get; init; } = new()
    {
        MapId = "moscow",
        TileX = 100,
        TileY = 33,
        PlaceNameEn = "GAI militia post"
    };

    public IReadOnlyDictionary<string, IReadOnlyList<string>> Barks { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

    public bool IsMapExempt(string? mapId)
    {
        if (string.IsNullOrWhiteSpace(mapId))
            return true;
        foreach (var prefix in ExemptMapPrefixes)
        {
            if (mapId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public bool IsMoscowRegion(string? mapId) =>
        !string.IsNullOrWhiteSpace(mapId) &&
        mapId.Contains("moscow", StringComparison.OrdinalIgnoreCase);

    public ReleaseSpotDef ReleaseSpotFor(string? mapId) =>
        IsMoscowRegion(mapId) ? MoscowRelease : DefaultRelease;

    public int StarsForHeat(float heat)
    {
        var stars = 0;
        for (var i = 0; i < Tiers.Count; i++)
        {
            if (heat >= Tiers[i].HeatThreshold && Tiers[i].Star > stars)
                stars = Tiers[i].Star;
        }

        return Math.Clamp(stars, 0, MaxStars);
    }

    public StarTierConfig? TierFor(int stars)
    {
        if (stars <= 0 || Tiers.Count == 0)
            return null;
        StarTierConfig? best = null;
        for (var i = 0; i < Tiers.Count; i++)
        {
            if (Tiers[i].Star == stars)
                return Tiers[i];
            if (Tiers[i].Star < stars && (best is null || Tiers[i].Star > best.Star))
                best = Tiers[i];
        }

        return best ?? Tiers[0];
    }

    public float ThresholdForStar(int star)
    {
        var tier = TierFor(star);
        return tier?.HeatThreshold ?? 0f;
    }

    public OfficerArchetypeDef GetArchetype(string id)
    {
        if (Archetypes.TryGetValue(id, out var def))
            return def;
        return Archetypes.Values.FirstOrDefault() ?? new OfficerArchetypeDef();
    }

    public string PickBark(string tag, Random rng)
    {
        if (!Barks.TryGetValue(tag, out var lines) || lines.Count == 0)
            return "";
        return lines[rng.Next(lines.Count)];
    }

    public static PoliceConfig LoadFromFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Police config not found: {path}", path);
        return Parse(File.ReadAllText(path), path);
    }

    public static PoliceConfig Parse(string json, string sourceName = "police.json")
    {
        var dto = JsonSerializer.Deserialize<PoliceConfigDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidDataException($"{sourceName}: deserialized to null.");

        if (dto.Tiers is null || dto.Tiers.Count == 0)
            throw new InvalidDataException($"{sourceName}: tiers must not be empty.");
        if (dto.Archetypes is null || dto.Archetypes.Count == 0)
            throw new InvalidDataException($"{sourceName}: archetypes must not be empty.");

        var archetypes = new Dictionary<string, OfficerArchetypeDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in dto.Archetypes)
        {
            if (string.IsNullOrWhiteSpace(a.Id))
                throw new InvalidDataException($"{sourceName}: archetype missing id.");
            if (string.IsNullOrWhiteSpace(a.NameEn))
                throw new InvalidDataException($"{sourceName}: archetype '{a.Id}' missing nameEn.");
            archetypes[a.Id] = new OfficerArchetypeDef
            {
                Id = a.Id.Trim(),
                NameEn = a.NameEn.Trim(),
                SpriteId = string.IsNullOrWhiteSpace(a.Sprite) ? "militia_patrol" : a.Sprite.Trim(),
                ColorKey = string.IsNullOrWhiteSpace(a.Color) ? "slateblue" : a.Color.Trim(),
                WeaponId = string.IsNullOrWhiteSpace(a.Weapon) ? "militia_pistol" : a.Weapon.Trim(),
                MaxHealth = Math.Max(1, a.MaxHealth ?? 75),
                Armor = Math.Clamp(a.Armor ?? 0f, 0f, 0.75f),
                SightRange = a.SightRange ?? 185f,
                SightFovDeg = a.SightFovDeg ?? 150f,
                PreferredRangeMin = a.PreferredRangeMin ?? 44f,
                PreferredRangeMax = a.PreferredRangeMax ?? 138f,
                TelegraphSeconds = a.TelegraphSeconds ?? 0.28f,
                FireInterval = a.FireInterval ?? 0.72f,
                BurstMagSize = Math.Max(1, a.BurstMagSize ?? 6),
                ReloadSeconds = a.ReloadSeconds ?? 1.45f,
                SirenLights = a.SirenLights ?? false,
                Neural = a.Neural ?? false
            };
        }

        var tiers = new List<StarTierConfig>(dto.Tiers.Count);
        foreach (var t in dto.Tiers.OrderBy(x => x.Star))
        {
            if (t.Star is < 1 or > MaxStars)
                throw new InvalidDataException($"{sourceName}: invalid star tier {t.Star}.");
            if (string.IsNullOrWhiteSpace(t.TitleEn))
                throw new InvalidDataException($"{sourceName}: star {t.Star} missing titleEn.");
            var mix = t.SpawnMix is { Count: > 0 } ? t.SpawnMix : new List<string> { "patrol" };
            foreach (var archId in mix)
            {
                if (!archetypes.ContainsKey(archId))
                    throw new InvalidDataException($"{sourceName}: star {t.Star} references unknown archetype '{archId}'.");
            }

            tiers.Add(new StarTierConfig
            {
                Star = t.Star,
                TitleEn = t.TitleEn.Trim(),
                HeatThreshold = Math.Max(1f, t.HeatThreshold),
                MaxActiveOfficers = Math.Max(1, t.MaxActiveOfficers),
                ReinforceIntervalSeconds = Math.Max(2f, t.ReinforceIntervalSeconds),
                SearchDurationSeconds = Math.Max(5f, t.SearchDurationSeconds),
                FineAmount = Math.Max(0, t.FineAmount),
                LethalByDefault = t.LethalByDefault,
                FollowThroughDoors = t.FollowThroughDoors,
                SpawnMix = mix
            });
        }

        var barks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        if (dto.Barks is not null)
        {
            foreach (var (k, v) in dto.Barks)
            {
                if (v is null)
                    continue;
                barks[k] = v.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();
            }
        }

        var existing = new HashSet<string>(
            dto.ExistingOfficers ?? new List<string>(),
            StringComparer.OrdinalIgnoreCase);

        return new PoliceConfig
        {
            Tiers = tiers,
            Crimes = dto.Crimes ?? new CrimeHeatConfig(),
            Archetypes = archetypes,
            ExistingOfficers = existing,
            ExemptMapPrefixes = dto.ExemptMapPrefixes is { Count: > 0 } ? dto.ExemptMapPrefixes : ["set_"],
            ArrestRadius = dto.ArrestRadius ?? 34f,
            SurrenderRadius = dto.SurrenderRadius ?? 108f,
            ArrestHoldSeconds = dto.ArrestHoldSeconds ?? 1.65f,
            ArrestDecayRate = dto.ArrestDecayRate ?? 1.2f,
            DoorBreachDelaySeconds = dto.DoorBreachDelaySeconds ?? 2.1f,
            DoorSightMemorySeconds = dto.DoorSightMemorySeconds ?? 3.5f,
            StandDownDespawnSeconds = dto.StandDownDespawnSeconds ?? 12f,
            DisguiseEvadeReduction = Math.Clamp(dto.DisguiseEvadeReduction ?? 0.6f, 0f, 0.95f),
            MaxSurrenderStars = Math.Clamp(dto.MaxSurrenderStars ?? 2, 1, MaxStars),
            HospitalFeeRatio = Math.Clamp(dto.HospitalFeeRatio ?? 0.1f, 0f, 0.5f),
            MaxHospitalFee = Math.Max(0, dto.MaxHospitalFee ?? 50),
            DefaultRelease = dto.DefaultRelease ?? new ReleaseSpotDef(),
            MoscowRelease = dto.MoscowRelease ?? new ReleaseSpotDef
            {
                MapId = "moscow",
                TileX = 100,
                TileY = 33,
                PlaceNameEn = "GAI militia post"
            },
            Barks = barks
        };
    }

    public static PoliceConfig Default() => new()
    {
        Tiers =
        [
            new StarTierConfig
            {
                Star = 1, TitleEn = "CITIZEN INQUIRY", HeatThreshold = 20f,
                MaxActiveOfficers = 2, ReinforceIntervalSeconds = 12f, SearchDurationSeconds = 18f,
                FineAmount = 25, LethalByDefault = false, FollowThroughDoors = false,
                SpawnMix = ["patrol"]
            },
            new StarTierConfig
            {
                Star = 2, TitleEn = "PATROL PURSUIT", HeatThreshold = 60f,
                MaxActiveOfficers = 3, ReinforceIntervalSeconds = 10f, SearchDurationSeconds = 26f,
                FineAmount = 65, LethalByDefault = true, FollowThroughDoors = true,
                SpawnMix = ["patrol", "patrol", "sergeant"]
            },
            new StarTierConfig
            {
                Star = 3, TitleEn = "MILITIA ALERT", HeatThreshold = 120f,
                MaxActiveOfficers = 4, ReinforceIntervalSeconds = 9f, SearchDurationSeconds = 35f,
                FineAmount = 130, LethalByDefault = true, FollowThroughDoors = true,
                SpawnMix = ["patrol", "sergeant", "sergeant"]
            },
            new StarTierConfig
            {
                Star = 4, TitleEn = "RIOT DETACHMENT", HeatThreshold = 220f,
                MaxActiveOfficers = 6, ReinforceIntervalSeconds = 8f, SearchDurationSeconds = 45f,
                FineAmount = 240, LethalByDefault = true, FollowThroughDoors = true,
                SpawnMix = ["sergeant", "riot", "riot"]
            },
            new StarTierConfig
            {
                Star = 5, TitleEn = "STATE EMERGENCY", HeatThreshold = 350f,
                MaxActiveOfficers = 7, ReinforceIntervalSeconds = 7f, SearchDurationSeconds = 55f,
                FineAmount = 400, LethalByDefault = true, FollowThroughDoors = true,
                SpawnMix = ["spetsnaz", "spetsnaz", "commander"]
            }
        ],
        Archetypes = new Dictionary<string, OfficerArchetypeDef>(StringComparer.OrdinalIgnoreCase)
        {
            ["patrol"] = new OfficerArchetypeDef
            {
                Id = "patrol", NameEn = "Militia Patrolman", SpriteId = "militia_patrol",
                WeaponId = "militia_pistol", MaxHealth = 75, Armor = 0f, SightRange = 185f, FireInterval = 0.78f
            },
            ["sergeant"] = new OfficerArchetypeDef
            {
                Id = "sergeant", NameEn = "Militia Sergeant", SpriteId = "militia_sergeant",
                WeaponId = "militia_shotgun", MaxHealth = 100, Armor = 0.15f, SightRange = 195f,
                PreferredRangeMin = 36f, PreferredRangeMax = 112f, FireInterval = 1.05f, BurstMagSize = 4,
                SirenLights = true
            },
            ["riot"] = new OfficerArchetypeDef
            {
                Id = "riot", NameEn = "OMON Trooper", SpriteId = "militia_riot",
                WeaponId = "militia_rifle", MaxHealth = 130, Armor = 0.35f, SightRange = 210f,
                PreferredRangeMin = 52f, PreferredRangeMax = 160f, FireInterval = 0.42f, BurstMagSize = 9,
                SirenLights = true
            },
            ["commander"] = new OfficerArchetypeDef
            {
                Id = "commander", NameEn = "Detachment Commander", SpriteId = "militia_commander",
                WeaponId = "militia_rifle", MaxHealth = 160, Armor = 0.35f, SightRange = 225f,
                PreferredRangeMin = 48f, PreferredRangeMax = 168f, FireInterval = 0.36f, BurstMagSize = 12,
                SirenLights = true, Neural = true
            },
            ["spetsnaz"] = new OfficerArchetypeDef
            {
                Id = "spetsnaz", NameEn = "Spetsnaz Operator", SpriteId = "militia_spetsnaz",
                WeaponId = "militia_rifle", MaxHealth = 140, Armor = 0.35f, SightRange = 230f, SightFovDeg = 165f,
                PreferredRangeMin = 48f, PreferredRangeMax = 164f, TelegraphSeconds = 0.22f, FireInterval = 0.42f,
                BurstMagSize = 10, ReloadSeconds = 1.6f, SirenLights = true, Neural = true
            }
        },
        ExistingOfficers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "sergeant_kovalyov",
            "guard_valera",
            "bg_msk_guard_door",
            "bg_msk_guard_hall",
            "bg_msk_guard_vault",
            "bg_msk_guard_monitors"
        }
    };

    private sealed class PoliceConfigDto
    {
        public List<StarTierDto>? Tiers { get; set; }
        public CrimeHeatConfig? Crimes { get; set; }
        public List<ArchetypeDto>? Archetypes { get; set; }
        public List<string>? ExistingOfficers { get; set; }
        public List<string>? ExemptMapPrefixes { get; set; }
        public float? ArrestRadius { get; set; }
        public float? SurrenderRadius { get; set; }
        public float? ArrestHoldSeconds { get; set; }
        public float? ArrestDecayRate { get; set; }
        public float? DoorBreachDelaySeconds { get; set; }
        public float? DoorSightMemorySeconds { get; set; }
        public float? StandDownDespawnSeconds { get; set; }
        public float? DisguiseEvadeReduction { get; set; }
        public int? MaxSurrenderStars { get; set; }
        public float? HospitalFeeRatio { get; set; }
        public int? MaxHospitalFee { get; set; }
        public ReleaseSpotDef? DefaultRelease { get; set; }
        public ReleaseSpotDef? MoscowRelease { get; set; }
        public Dictionary<string, List<string>>? Barks { get; set; }
    }

    private sealed class StarTierDto
    {
        public int Star { get; set; }
        public string? TitleEn { get; set; }
        public float HeatThreshold { get; set; }
        public int MaxActiveOfficers { get; set; }
        public float ReinforceIntervalSeconds { get; set; }
        public float SearchDurationSeconds { get; set; }
        public int FineAmount { get; set; }
        public bool LethalByDefault { get; set; }
        public bool FollowThroughDoors { get; set; }
        public List<string>? SpawnMix { get; set; }
    }

    private sealed class ArchetypeDto
    {
        public string? Id { get; set; }
        public string? NameEn { get; set; }
        public string? Sprite { get; set; }
        public string? Color { get; set; }
        public string? Weapon { get; set; }
        public int? MaxHealth { get; set; }
        public float? Armor { get; set; }
        public float? SightRange { get; set; }
        public float? SightFovDeg { get; set; }
        public float? PreferredRangeMin { get; set; }
        public float? PreferredRangeMax { get; set; }
        public float? TelegraphSeconds { get; set; }
        public float? FireInterval { get; set; }
        public int? BurstMagSize { get; set; }
        public float? ReloadSeconds { get; set; }
        public bool? SirenLights { get; set; }
        public bool? Neural { get; set; }
    }
}
