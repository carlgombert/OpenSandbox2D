namespace FreeTown.NpcAi;

public enum NpcActivity
{
    Idle,
    Sleep,
    Work,
    Wander
}

public static class NpcActivityParser
{
    public static NpcActivity Parse(string? value) =>
        (value ?? "idle").Trim().ToLowerInvariant() switch
        {
            "sleep" => NpcActivity.Sleep,
            "work" => NpcActivity.Work,
            "wander" => NpcActivity.Wander,
            _ => NpcActivity.Idle
        };
}
