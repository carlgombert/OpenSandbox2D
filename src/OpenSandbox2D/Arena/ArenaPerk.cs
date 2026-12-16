namespace OpenSandbox2D.Arena;

/// <summary>
/// One-slot tactical combat perk attached to an Arena loadout. Pure data so both
/// solo combat, bot simulation, and LAN host arbitration share identical numbers.
/// </summary>
public sealed record ArenaPerkDef(
    string Id,
    string Name,
    string ShortTag,
    string Description,
    float ReloadSpeedScale = 1f,
    float MoveSpeedScale = 1f,
    int StartingArmor = 0,
    bool HiddenFromUav = false,
    float RegenDelayScale = 1f,
    float RegenRateScale = 1f);

public static class ArenaPerks
{
    public const string SleightOfHand = "sleight_of_hand";
    public const string Lightweight = "lightweight";
    public const string BallisticPlate = "ballistic_plate";
    public const string Ghost = "ghost";
    public const string FieldMedic = "field_medic";

    public static IReadOnlyList<ArenaPerkDef> All { get; } = new[]
    {
        new ArenaPerkDef(
            SleightOfHand,
            "Sleight of Hand",
            "FAST RELOAD",
            "Reload all weapons 35% faster.",
            ReloadSpeedScale: 1.35f),
        new ArenaPerkDef(
            Lightweight,
            "Lightweight",
            "FAST MOVE",
            "Sprint and strafe 15% faster.",
            MoveSpeedScale: 1.15f),
        new ArenaPerkDef(
            BallisticPlate,
            "Ballistic Plate",
            "ARMOR +40",
            "Spawn with +40 torso ballistic armor.",
            StartingArmor: 40),
        new ArenaPerkDef(
            Ghost,
            "Ghost",
            "UAV STEALTH",
            "Stay hidden from enemy UAV Recon sweeps.",
            HiddenFromUav: true),
        new ArenaPerkDef(
            FieldMedic,
            "Field Medic",
            "FAST REGEN",
            "Health regen triggers sooner and heals 40% faster.",
            RegenDelayScale: 0.65f,
            RegenRateScale: 1.40f)
    };

    private static readonly Dictionary<string, ArenaPerkDef> ById =
        All.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);

    public static ArenaPerkDef Default => All[0];

    public static ArenaPerkDef Get(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id) && ById.TryGetValue(id.Trim(), out var perk))
            return perk;
        return Default;
    }

    public static bool Exists(string? id) =>
        !string.IsNullOrWhiteSpace(id) && ById.ContainsKey(id.Trim());
}
