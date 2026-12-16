using System.Text.Json;

namespace OpenSandbox2D.Combat;

/// <summary>Global combat tuning from <c>content/data/combat.json</c>. Pure.</summary>
public sealed class CombatConfig
{
    /// <summary>Weapon ids on number keys 1..n.</summary>
    public List<string> Slots { get; init; } = new() { "pistol", "shotgun", "rifle" };
    public string NpcWeapon { get; init; } = "npc_pistol";

    /// <summary>Bullets fly this many px above their ground point (hand height in 3/4 view).</summary>
    public float BulletHeight { get; init; } = 9f;
    /// <summary>Gunshots alert NPCs within this radius.</summary>
    public float AlertRadius { get; init; } = 180f;
    /// <summary>Tile kinds bullets fly over even though they block walking.</summary>
    public List<string> PassThroughTiles { get; init; } = new() { "water" };

    public float PlayerInvulnerable { get; init; } = 0.6f;
    public float PlayerHitKnockback { get; init; } = 110f;
    public float PlayerHitTrauma { get; init; } = 0.55f;
    public float PlayerHitStop { get; init; } = 0.08f;
    /// <summary>Corpses slide further than living targets.</summary>
    public float DeathKnockbackScale { get; init; } = 1.8f;
    public float KnockbackDecay { get; init; } = 14f;
    public float KillTrauma { get; init; } = 0.3f;

    /// <summary>Gun stays drawn this long after the last shot, then holsters.</summary>
    public float HolsterDelay { get; init; } = 4f;
    /// <summary>Camera leans this fraction of the way toward the crosshair while the gun is drawn.</summary>
    public float LookAhead { get; init; } = 0.22f;
    public float LookAheadMax { get; init; } = 40f;
    public float ShakeMaxOffset { get; init; } = 5f;
    public float ShakeDecay { get; init; } = 1.7f;

    /// <summary>Coin values sprayed when an NPC dies.</summary>
    public List<int> DeathCoins { get; init; } = new() { 2, 2, 1 };

    public static CombatConfig LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return new CombatConfig();
        return Parse(File.ReadAllText(path));
    }

    public static CombatConfig Parse(string json) =>
        JsonSerializer.Deserialize<CombatConfig>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? new CombatConfig();
}
