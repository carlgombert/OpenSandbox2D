namespace OpenSandbox2D.Arena;

public readonly record struct ArenaPayoutResult(
    int PlacementBonus,
    int KillBonus,
    int StreakBonus,
    int Total)
{
    public static ArenaPayoutResult Zero => new(0, 0, 0, 0);
}

/// <summary>
/// Sandbox Prize Purse: rewards completed Arena matches with spendable OpenSandbox2D cash
/// deposited into the player's <c>Wallet</c>. Scaled by placement, kills, and bot difficulty.
/// </summary>
public static class ArenaPayout
{
    public static ArenaPayoutResult Calculate(
        ArenaCombatant player,
        bool won,
        int placementRank,
        BotDifficulty difficulty)
    {
        float diffScale = difficulty switch
        {
            BotDifficulty.Recruit => 0.80f,
            BotDifficulty.Regular => 1.00f,
            BotDifficulty.Hardened => 1.25f,
            BotDifficulty.Veteran => 1.50f,
            BotDifficulty.Neural => 1.75f,
            _ => 1.0f
        };

        int basePlacement = won ? 180 : placementRank switch
        {
            1 => 180,
            2 => 110,
            3 => 75,
            _ => 45
        };

        int placement = (int)MathF.Round(basePlacement * diffScale);
        int kills = (int)MathF.Round(player.Kills * 12f * diffScale);
        int streaks = (int)MathF.Round(player.BestStreak * 8f * diffScale);
        return new ArenaPayoutResult(placement, kills, streaks, placement + kills + streaks);
    }
}
