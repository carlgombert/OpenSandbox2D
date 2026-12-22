namespace OpenSandbox2D.Audio;

/// <summary>Sound effect ids for world feel, UI, dialogue, and apartment interaction.</summary>
public static class WorldSfx
{
    public const string StepStone = "step_stone";
    public const string StepWood = "step_wood";
    public const string StepGrass = "step_grass";
    public const string StepGravel = "step_gravel";
    public const string StepCarpet = "step_carpet";
    public const string StepMud = "step_mud";

    public const string DoorOpen = "door_open";

    public const string CoinBounce = "coin_bounce";
    public const string CoinPickup = "coin_pickup";
    public const string ItemPickup = "item_pickup";
    public const string ItemDrop = "item_drop";
    public const string Eat = "eat";
    public const string Drink = "drink";
    public const string Bandage = "bandage";

    public const string UiClick = "ui_click";
    public const string UiMove = "ui_move";
    public const string UiOpen = "ui_open";
    public const string UiClose = "ui_close";
    public const string UiError = "ui_error";
    public const string PaperOpen = "paper_open";
    public const string PaperClose = "paper_close";

    public const string DialogueOpen = "dialogue_open";
    public const string DialogueVoice = "dialogue_voice";

    public const string SleepStart = "sleep_start";
    public const string SleepWake = "sleep_wake";

    public const string DecorLift = "decor_lift";
    public const string DecorRotate = "decor_rotate";
    public const string DecorPlace = "decor_place";
    public const string DecorStore = "decor_store";

    public const string PoliceWhistle = "police_whistle";
    public const string PoliceSiren = "police_siren";
    public const string PoliceRadio = "police_radio";
    public const string PoliceCuffs = "police_cuffs";
    public const string WantedUp = "wanted_up";
    public const string WantedClear = "wanted_clear";

    public const string ThunderNear = "thunder_near";
    public const string ThunderFar = "thunder_far";
    public const string MeleeWhoosh = "melee_whoosh";
    public const string MeleeHit = "melee_hit";
    public const string MeleeHeavy = "melee_heavy";
    public const string MeleeBlock = "melee_block";
    public const string MeleeGrab = "melee_grab";
    public const string MeleeSlam = "melee_slam";
    public const string MeleeKo = "melee_ko";

    /// <summary>All world-feel recipe ids expected to exist in content/data/sfx.json.</summary>
    public static readonly IReadOnlyList<string> AllIds =
    [
        StepStone, StepWood, StepGrass, StepGravel, StepCarpet, StepMud,
        DoorOpen,
        CoinBounce, CoinPickup, ItemPickup, ItemDrop, Eat, Drink, Bandage,
        UiClick, UiMove, UiOpen, UiClose, UiError, PaperOpen, PaperClose,
        DialogueOpen, DialogueVoice,
        SleepStart, SleepWake,
        DecorLift, DecorRotate, DecorPlace, DecorStore,
        PoliceWhistle, PoliceSiren, PoliceRadio, PoliceCuffs, WantedUp, WantedClear,
        ThunderNear, ThunderFar,
        MeleeWhoosh, MeleeHit, MeleeHeavy, MeleeBlock, MeleeGrab, MeleeSlam, MeleeKo
    ];

    /// <summary>Deterministic vocal pitch offset in [-0.22, +0.22] octaves per speaker.</summary>
    public static float VoicePitch(string? speaker)
    {
        if (string.IsNullOrWhiteSpace(speaker))
            return 0f;

        uint hash = 2166136261u;
        foreach (var ch in speaker)
        {
            hash ^= char.ToLowerInvariant(ch);
            hash *= 16777619u;
        }

        // Map to [-1, 1] then scale to [-0.22, +0.22] octaves.
        var unit = (hash % 1001u) / 500f - 1f;
        return unit * 0.22f;
    }
}
