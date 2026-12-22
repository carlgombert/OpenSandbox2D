namespace OpenSandbox2D.Stats;

/// <summary>Ids the recorder writes. Labels, categories and formats live in content/data/stats.json.</summary>
public static class StatIds
{
    // general
    public const string TimePlayed = "time_played";
    public const string DaysReached = "days_reached";
    public const string DistanceWalked = "distance_walked";
    public const string TrainRides = "train_rides";
    public const string NightsSlept = "nights_slept";

    // money
    public const string MoneyEarned = "money_earned";
    public const string MoneySpent = "money_spent";
    public const string CashPeak = "cash_peak";
    public const string ItemsBought = "items_bought";

    // casino
    public const string CasinoBets = "casino_bets";
    public const string CasinoWagered = "casino_wagered";
    public const string CasinoPaidOut = "casino_paid_out";
    public const string CasinoBiggestPayout = "casino_biggest_payout";

    // combat
    public const string ShotsFired = "shots_fired";
    public const string HitsLanded = "hits_landed";
    public const string MeleeSwings = "melee_swings";
    public const string PeopleKilled = "people_killed";
    public const string HeadshotKills = "headshot_kills";
    public const string OfficersKilled = "officers_killed";
    public const string AnimalsHit = "animals_hit";
    public const string DamageTaken = "damage_taken";
    public const string Deaths = "deaths";

    // police
    public const string TimesWanted = "times_wanted";
    public const string PeakWanted = "peak_wanted";
    public const string Escapes = "escapes";
    public const string Arrests = "arrests";
    public const string Surrenders = "surrenders";
    public const string FinesPaid = "fines_paid";

    // work
    public const string FishCaught = "fish_caught";
    public const string JunkCaught = "junk_caught";
    public const string FishSold = "fish_sold";
    public const string FishIncome = "fish_income";
    public const string ShiftsWorked = "shifts_worked";
    public const string FactoryWages = "factory_wages";

    // arena
    public const string ArenaMatches = "arena_matches";
    public const string ArenaWins = "arena_wins";
    public const string ArenaKills = "arena_kills";
    public const string ArenaDeaths = "arena_deaths";
    public const string ArenaBestKills = "arena_best_kills";
    public const string ArenaPrize = "arena_prize";
}
