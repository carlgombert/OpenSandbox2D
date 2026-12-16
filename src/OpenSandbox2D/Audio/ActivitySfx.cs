namespace OpenSandbox2D.Audio;

/// <summary>Sound effect ids for casino games and the Pressworks sorting-line job.</summary>
public static class ActivitySfx
{
    public const string CasinoChip = "casino_chip";
    public const string CasinoChipClear = "casino_chip_clear";
    public const string CasinoWin = "casino_win";
    public const string CasinoBigWin = "casino_big_win";
    public const string CasinoLose = "casino_lose";
    public const string CasinoPush = "casino_push";

    public const string CardDeal = "card_deal";
    public const string CardFlip = "card_flip";

    public const string RouletteSpin = "roulette_spin";
    public const string RouletteTick = "roulette_tick";
    public const string RouletteDrop = "roulette_drop";

    public const string SlotLever = "slot_lever";
    public const string SlotTick = "slot_tick";
    public const string SlotStop = "slot_stop";
    public const string SlotCoinTick = "slot_coin_tick";

    public const string FactoryGate = "factory_gate";
    public const string FactorySortOk = "factory_sort_ok";
    public const string FactorySortBad = "factory_sort_bad";
    public const string FactoryAmendment = "factory_amendment";
    public const string FactoryMultUp = "factory_mult_up";
    public const string FactoryWhistle = "factory_whistle";

    /// <summary>All activity recipe ids expected to exist in content/data/sfx.json.</summary>
    public static readonly IReadOnlyList<string> AllIds =
    [
        CasinoChip, CasinoChipClear, CasinoWin, CasinoBigWin, CasinoLose, CasinoPush,
        CardDeal, CardFlip,
        RouletteSpin, RouletteTick, RouletteDrop,
        SlotLever, SlotTick, SlotStop, SlotCoinTick,
        FactoryGate, FactorySortOk, FactorySortBad, FactoryAmendment, FactoryMultUp, FactoryWhistle
    ];
}
