namespace OpenSandbox2D.NpcAi;

public enum NpcTier
{
    Key,
    Regular,
    Background
}

public static class NpcTierParser
{
    public static NpcTier Parse(string? value) =>
        (value ?? "regular").Trim().ToLowerInvariant() switch
        {
            "key" => NpcTier.Key,
            "background" => NpcTier.Background,
            _ => NpcTier.Regular
        };
}
