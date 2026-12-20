using OpenSandbox2D.Combat;
using OpenSandbox2D.Economy;
using OpenSandbox2D.World;

namespace OpenSandbox2D.Arena;

/// <summary>Battle Royale rules on top of the Arena match: deploy, one life, placements, the storm's kills.</summary>
public sealed partial class ArenaMatchState
{
    public const string StormWeaponId = "storm";
    public const float RoyaleSpawnProtection = 2f;
    /// <summary>Seconds the match runs on after the last human is out, so their death screen can play.</summary>
    public const float RoyaleHumansOutSeconds = 6f;
    private const string Knife = "combat_knife";

    private float _royaleEndTimer = -1f;

    /// <summary>Storm, chests and loot (null outside Battle Royale).</summary>
    public RoyaleMatch? Royale { get; private set; }

    /// <summary>The match seed (host and guests share it, so the static loot and storm come out the same).</summary>
    public int Seed => _seed;
    public RoyaleCatalog? RoyaleCatalog => _catalog.Royale;

    public int RoyaleAliveCount => _combatants.Count(c => c.Alive && !c.Departed);
    public int RoyaleFieldSize => _combatants.Count;

    /// <summary>Uses a storm and loot layer built by the caller (before <see cref="InitializeFromLobby"/>).</summary>
    public void AttachRoyale(RoyaleMatch royale) => Royale = royale;

    public static bool IsStormWeapon(string? weaponId) =>
        string.Equals(weaponId, StormWeaponId, StringComparison.OrdinalIgnoreCase);

    private static string KillWeaponName(string weaponId, Weapon? weapon)
    {
        if (IsStormWeapon(weaponId)) return "Storm";
        if (string.Equals(weaponId, "mortar", StringComparison.OrdinalIgnoreCase)) return "Mortar Strike";
        return weapon?.Name ?? weaponId;
    }

    /// <summary>True where a fighter's feet can stand (12×16 body above the point).</summary>
    public static bool FeetWalkable(TileMap map, float x, float y) =>
        x >= 8f && y >= 16f && x <= map.Width * map.TileSize - 8f && y <= map.Height * map.TileSize - 2f &&
        !Collision.OverlapsSolid(map, x - 6f, y - 16f, 12f, 16f);

    public static RoyaleMatch? CreateRoyale(ArenaMatchConfig config, ArenaCatalog catalog, ArenaMapDef mapDef, TileMap? tileMap, int seed)
    {
        if (catalog.Royale is null || mapDef.Royale is null)
            return null;
        int ts = tileMap?.TileSize ?? 16;
        int w = tileMap?.Width ?? 128;
        int h = tileMap?.Height ?? 128;
        Func<float, float, bool>? walk = tileMap is null ? null : (x, y) => FeetWalkable(tileMap, x, y);
        var royale = new RoyaleMatch(catalog.Royale, mapDef.Royale, ts, w, h, seed,
            RoyaleMatch.StormScale(config.RoyaleStormPace), config.RoyaleRichLoot, walk);
        royale.SeedLoot();
        return royale;
    }

    private void PrepareRoyaleDeploy(TileMap? tileMap)
    {
        Royale ??= CreateRoyale(Config, _catalog, MapDef, tileMap, _seed);
        var cat = _catalog.Royale;
        PhaseTimer = cat?.DeploySeconds ?? WarmupSeconds;
        Func<string, int> stack = cat is null ? _ => 1 : cat.StackOf;
        foreach (var c in _combatants)
        {
            c.Royale = new RoyaleKit(new Inventory(stack));
            c.PrepareForSpawn(Config.BaseMaxHealth, armorOverride: 0, maxArmorOverride: RoyaleConsumables.MaxShield);
            c.ActivePrimary = true;
            if (Royale is not null)
            {
                // Bots choose now; everyone waits above the map (their body parks at a random landing spot).
                var (x, y) = c.IsBot ? Royale.PickBotLanding() : Royale.RandomLanding();
                if (c.IsBot)
                {
                    c.Royale.HasLandingPick = true;
                    c.Royale.LandingX = x;
                    c.Royale.LandingY = y;
                }
                c.X = x;
                c.Y = y;
            }
        }
    }

    /// <summary>A human's click on the deploy map (host applies its own and guests' picks).</summary>
    public bool SetLandingPick(string key, float x, float y)
    {
        if (!Config.IsBattleRoyale || Phase != ArenaMatchPhase.Warmup || Find(key)?.Royale is not { } kit)
            return false;
        kit.HasLandingPick = true;
        kit.LandingX = x;
        kit.LandingY = y;
        return true;
    }

    /// <summary>The deploy timer ran out: everyone lands where they chose, with no shield and a knife.</summary>
    private void DeployRoyale()
    {
        var placed = new List<(float X, float Y)>();
        foreach (var c in _combatants)
        {
            if (c.Departed || c.Royale is not { } kit)
                continue;
            float x = c.X, y = c.Y;
            if (Royale is not null)
            {
                (x, y) = kit.HasLandingPick ? Royale.ResolveLanding(kit.LandingX, kit.LandingY) : Royale.RandomLanding();
                // Two fighters picking the same spot land a few steps apart.
                for (int tries = 0; tries < 8 && placed.Any(p => MathF.Abs(p.X - x) < 14f && MathF.Abs(p.Y - y) < 14f); tries++)
                {
                    float a = (float)(_rng.NextDouble() * Math.PI * 2);
                    var (nx, ny) = Royale.ResolveLanding(x + MathF.Cos(a) * 20f, y + MathF.Sin(a) * 20f);
                    x = nx;
                    y = ny;
                }
            }
            placed.Add((x, y));
            c.X = x;
            c.Y = y;
            c.PrepareForSpawn(Config.BaseMaxHealth, armorOverride: 0, maxArmorOverride: RoyaleConsumables.MaxShield);
            c.SpawnProtection = RoyaleSpawnProtection;
            _events.Add(new ArenaMatchEvent(ArenaMatchEventKind.CombatantRespawned, c.Key, "", "", 0, c.X, c.Y));
        }
    }

    private (string Primary, string Secondary) RoyaleWeaponsFor(ArenaCombatant c)
    {
        if (c.Royale is not { } kit)
            return (Knife, Knife);
        if (!c.IsBot)
            return (kit.HeldWeaponId, kit.HeldWeaponId);
        if (_catalog.Royale is null)
            return (Knife, Knife);
        var w = kit.BotWeapons(_catalog.Royale, _weapons);
        return (w.Primary, w.Secondary);
    }

    /// <summary>Damage scale of a shot from <paramref name="c"/>'s weapon: its rarity tier (1 outside Battle Royale).</summary>
    public float RoyaleDamageScale(ArenaCombatant? c, string weaponId)
    {
        if (!Config.IsBattleRoyale || c?.Royale is not { } kit || _catalog.Royale is null)
            return 1f;
        if (_weapons.TryGetValue(weaponId, out var w) && w.IsMelee)
            return 1f;
        return RoyaleRarities.DamageScale(kit.RarityOf(_catalog.Royale, weaponId));
    }

    private void AssignRoyalePlacement(ArenaCombatant victim)
    {
        if (victim.Royale is not { } kit)
            return;
        kit.CancelUse();
        if (kit.Placement <= 0)
            kit.Placement = RoyaleAliveCount + 1;
    }

    private void StepRoyaleRules(float dt)
    {
        foreach (var c in _combatants)
        {
            if (c.Alive && c.Royale is { } kit)
                kit.TimeAlive += dt;
        }

        // When every human is out, the bots' fight is not waited on.
        bool anyHuman = _combatants.Any(c => !c.IsBot);
        bool humanAlive = _combatants.Any(c => !c.IsBot && c.Alive && !c.Departed);
        if (anyHuman && !humanAlive)
        {
            if (_royaleEndTimer < 0f)
                _royaleEndTimer = RoyaleHumansOutSeconds;
            _royaleEndTimer -= dt;
            if (_royaleEndTimer <= 0f)
                EndMatch();
        }
    }

    private IReadOnlyList<ArenaCombatant> RoyaleStandings() =>
        _combatants
            .OrderByDescending(c => c.Alive && !c.Departed ? 1 : 0)
            .ThenBy(c => c.Royale is { Placement: > 0 } k ? k.Placement : int.MaxValue)
            .ThenByDescending(c => c.Kills)
            .ThenByDescending(c => c.Royale?.DamageDealt ?? 0)
            .ToList();

    private void FinishRoyale(IReadOnlyList<ArenaCombatant> ranked)
    {
        WinningTeam = ArenaTeam.None;
        var alive = _combatants.Where(c => c.Alive && !c.Departed).ToList();
        if (alive.Count == 1)
        {
            var winner = alive[0];
            if (winner.Royale is { } kit)
                kit.Placement = 1;
            WinningCombatantKey = winner.Key;
            WinnerHeadline = $"{winner.Name.ToUpperInvariant()} IS THE LAST ONE STANDING";
            return;
        }

        // Ended early (every human out): the bots still standing share the next places.
        int place = 1;
        foreach (var c in ranked)
        {
            if (c.Royale is { } k && c.Alive && !c.Departed)
                k.Placement = place;
            place++;
        }
        WinningCombatantKey = "";
        WinnerHeadline = $"{alive.Count} STILL STANDING";
    }
}
