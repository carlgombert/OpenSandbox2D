namespace OpenSandbox2D.NpcAi;

public enum NpcActivity
{
    Sleep,
    Work,
    Idle,
    Wander,
    Patrol,
    Observe,
    Socialize
}

public static class NpcActivityParser
{
    public static NpcActivity Parse(string? value) =>
        (value ?? "").Trim().ToLowerInvariant() switch
        {
            "sleep" => NpcActivity.Sleep,
            "work" => NpcActivity.Work,
            "wander" => NpcActivity.Wander,
            "patrol" => NpcActivity.Patrol,
            "observe" => NpcActivity.Observe,
            "socialize" => NpcActivity.Socialize,
            _ => NpcActivity.Idle
        };
}
