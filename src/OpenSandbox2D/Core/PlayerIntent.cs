namespace OpenSandbox2D.Core;

/// <summary>Per-player intent. Simulation never reads devices directly.</summary>
public readonly struct PlayerIntent
{
    public int PlayerId { get; }
    public int MoveX { get; }
    public int MoveY { get; }
    public bool Confirm { get; }
    public float AimX { get; }
    public float AimY { get; }
    public bool Fire { get; }
    /// <summary>1–9 selects weapon or furniture slot; 0 means no change.</summary>
    public int WeaponSlot { get; }
    public bool DecorToggle { get; }
    public bool DecorRotate { get; }
    public bool DecorRemove { get; }
    /// <summary>Hit / secondary action (blackjack).</summary>
    public bool Hit { get; }
    public bool InventoryToggle { get; }
    public int InventoryScroll { get; }
    /// <summary>Toggle roulette table (bar).</summary>
    public bool RouletteToggle { get; }
    /// <summary>Toggle slot machine (bar).</summary>
    public bool SlotsToggle { get; }
    /// <summary>Edge-triggered menu navigation (-1, 0, 1); casino board cursor.</summary>
    public int NavX { get; }
    public int NavY { get; }
    /// <summary>Mouse in virtual render-target pixels; valid when <see cref="PointerActive"/>.</summary>
    public float PointerX { get; }
    public float PointerY { get; }
    public bool PointerActive { get; }
    /// <summary>Left button pressed this frame (UI click).</summary>
    public bool Click { get; }
    /// <summary>Right button or Backspace pressed this frame (UI undo).</summary>
    public bool Undo { get; }
    /// <summary>Double down (blackjack).</summary>
    public bool Double { get; }
    /// <summary>Escape pressed: close the open table or menu.</summary>
    public bool Cancel { get; }
    /// <summary>Mouse wheel: cycle the hotbar (+1 next slot, -1 previous).</summary>
    public int HotbarScroll { get; }
    /// <summary>Shift held: clicks move stacks between hotbar and bag.</summary>
    public bool QuickMove { get; }
    /// <summary>Q pressed: drop one of the selected hotbar item.</summary>
    public bool Drop { get; }
    /// <summary>R pressed: reload the equipped gun.</summary>
    public bool Reload { get; }
    /// <summary>Space, Enter or left mouse held: fishing rod (cast, reel).</summary>
    public bool Hold { get; }
    /// <summary>J pressed: open the player menu on the journal tab (or close it).</summary>
    public bool JournalToggle { get; }
    /// <summary>M pressed: open the player menu on the map tab (or close it).</summary>
    public bool MapToggle { get; }
    /// <summary>Tab pressed: next tab in the player menu.</summary>
    public bool MenuTab { get; }
    /// <summary>Shift held: moderate sprint while moving in the world.</summary>
    public bool Sprint { get; }
    /// <summary>E pressed: surrender to a nearby militia officer while wanted.</summary>
    public bool Surrender { get; }
    /// <summary>V pressed in Arena: quick combat-knife melee cleave.</summary>
    public bool QuickMelee { get; }
    /// <summary>X pressed in Arena: activate ready killstreak (UAV / Flak Vest / Mortar).</summary>
    public bool ActivateStreak { get; }
    /// <summary>Tab held in Arena: display live match scoreboard.</summary>
    public bool Scoreboard { get; }
    /// <summary>L pressed in Arena: open loadout selector while dead or in lobby.</summary>
    public bool LoadoutSwap { get; }
    /// <summary>E held: Battle Royale chest opening (pressed is <see cref="Surrender"/>, which picks loot up).</summary>
    public bool InteractHeld { get; }
    /// <summary>Left mouse pressed in the world: unarmed melee strike (when no gun is equipped).</summary>
    public bool MeleeAttack { get; }
    /// <summary>Right mouse pressed in the world: grapple, tackle, throw, suplex or takedown.</summary>
    public bool MeleeGrab { get; }
    /// <summary>C or Ctrl held: melee guard; tapped while moving: dodge step; in clinch: release.</summary>
    public bool MeleeGuard { get; }
    /// <summary>E or right mouse pressed: pick up a nearby loose object/animal/body, or set down what is held.</summary>
    public bool Grab { get; }

    public PlayerIntent(
        int playerId,
        int moveX,
        int moveY,
        bool confirm,
        float aimX = 0f,
        float aimY = 0f,
        bool fire = false,
        int weaponSlot = 0,
        bool decorToggle = false,
        bool decorRotate = false,
        bool decorRemove = false,
        bool hit = false,
        bool inventoryToggle = false,
        int inventoryScroll = 0,
        bool rouletteToggle = false,
        bool slotsToggle = false,
        int navX = 0,
        int navY = 0,
        float pointerX = 0f,
        float pointerY = 0f,
        bool pointerActive = false,
        bool click = false,
        bool undo = false,
        bool doubleDown = false,
        bool cancel = false,
        int hotbarScroll = 0,
        bool quickMove = false,
        bool drop = false,
        bool reload = false,
        bool hold = false,
        bool journalToggle = false,
        bool mapToggle = false,
        bool menuTab = false,
        bool sprint = false,
        bool surrender = false,
        bool quickMelee = false,
        bool activateStreak = false,
        bool scoreboard = false,
        bool loadoutSwap = false,
        bool interactHeld = false,
        bool meleeAttack = false,
        bool meleeGrab = false,
        bool meleeGuard = false,
        bool grab = false)
    {
        PlayerId = playerId;
        MoveX = moveX;
        MoveY = moveY;
        Confirm = confirm;
        AimX = aimX;
        AimY = aimY;
        Fire = fire;
        WeaponSlot = weaponSlot;
        DecorToggle = decorToggle;
        DecorRotate = decorRotate;
        DecorRemove = decorRemove;
        Hit = hit;
        InventoryToggle = inventoryToggle;
        InventoryScroll = inventoryScroll;
        RouletteToggle = rouletteToggle;
        SlotsToggle = slotsToggle;
        NavX = navX;
        NavY = navY;
        PointerX = pointerX;
        PointerY = pointerY;
        PointerActive = pointerActive;
        Click = click;
        Undo = undo;
        Double = doubleDown;
        Cancel = cancel;
        HotbarScroll = hotbarScroll;
        QuickMove = quickMove;
        Drop = drop;
        Reload = reload;
        Hold = hold;
        JournalToggle = journalToggle;
        MapToggle = mapToggle;
        MenuTab = menuTab;
        Sprint = sprint;
        Surrender = surrender;
        QuickMelee = quickMelee;
        ActivateStreak = activateStreak;
        Scoreboard = scoreboard;
        LoadoutSwap = loadoutSwap;
        InteractHeld = interactHeld;
        MeleeAttack = meleeAttack;
        MeleeGrab = meleeGrab;
        MeleeGuard = meleeGuard;
        Grab = grab;
    }

    public static PlayerIntent None(int playerId) => new(playerId, 0, 0, false);

    /// <summary>The same intent with mouse buttons and confirm removed: the HUD already used them.</summary>
    public PlayerIntent WithoutClicks() => new(
        PlayerId, MoveX, MoveY, false, AimX, AimY, false, WeaponSlot, DecorToggle, DecorRotate, DecorRemove,
        Hit, InventoryToggle, InventoryScroll, RouletteToggle, SlotsToggle, NavX, NavY, PointerX, PointerY,
        PointerActive, false, false, Double, Cancel, HotbarScroll, QuickMove, Drop, Reload, Hold,
        JournalToggle, MapToggle, MenuTab, Sprint, Surrender, QuickMelee, ActivateStreak, Scoreboard, LoadoutSwap,
        InteractHeld, meleeAttack: false, meleeGrab: false, meleeGuard: MeleeGuard, grab: Grab);
}
