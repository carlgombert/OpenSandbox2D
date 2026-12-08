namespace FreeTown.Combat;

public enum PanicKind
{
    Ignore,
    Flee,
    Fight
}

public static class PanicKindParser
{
    public static PanicKind Parse(string? value) =>
        (value ?? "ignore").Trim().ToLowerInvariant() switch
        {
            "flee" => PanicKind.Flee,
            "fight" => PanicKind.Fight,
            _ => PanicKind.Ignore
        };
}
