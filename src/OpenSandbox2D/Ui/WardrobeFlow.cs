using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Rendering;

namespace OpenSandbox2D.Ui;

/// <summary>
/// The local player's look. A new game opens the character creator; after that the look only
/// changes at the barber or the clothes shop, which charge for it. Recomposes the player sprite
/// while the screen is open and puts it back if the player walks out without paying.
/// The look itself is stored in the save game (see Game1.FrontEnd).
/// </summary>
public sealed class WardrobeFlow
{
    private readonly GameHud _hud;
    private readonly PlayerLookComposer _composer;
    private readonly LookCatalog _catalog;
    private readonly Wallet _wallet;
    private readonly int _playerId;
    private readonly Action<string> _log;
    private bool _creating;

    /// <summary>Raised when a shop visit ends with a different look (used for the disguise heat bonus).</summary>
    public event Action<int>? LookChanged;

    /// <summary>Raised when the player finishes the character creator.</summary>
    public event Action? Created;

    public WardrobeFlow(GameHud hud, PlayerLookComposer composer, LookCatalog catalog, Wallet wallet, int playerId, Action<string> log)
    {
        _hud = hud;
        _composer = composer;
        _catalog = catalog;
        _wallet = wallet;
        _playerId = playerId;
        _log = log;
        Look = catalog.Default;
        Apply(Look);
    }

    public PlayerAppearance Look { get; private set; }

    public bool IsOpen => _hud.IsWardrobeOpen;

    /// <summary>The character creator is up (a new game waits on it).</summary>
    public bool IsCreating => IsOpen && _creating;

    /// <summary>Set the look without any screen (loading a save, a fresh session).</summary>
    public void SetLook(PlayerAppearance look)
    {
        Look = _catalog.Normalize(look);
        Apply(Look);
    }

    public PlayerAppearance DefaultLook => _catalog.Default;

    /// <summary>Back to the catalog default (a fresh session, before the creator).</summary>
    public void ResetLook() => SetLook(_catalog.Default);

    public void OpenCreator()
    {
        _creating = true;
        _hud.OpenWardrobe(Look, PlayerLookComposer.SpriteIdFor(_playerId), WardrobeSession.Creator, _wallet.Balance);
    }

    public void OpenShop(LookShopDef shop)
    {
        _creating = false;
        _hud.OpenWardrobe(Look, PlayerLookComposer.SpriteIdFor(_playerId), WardrobeSession.Shop(shop), _wallet.Balance);
    }

    /// <summary>Screenshot harness: an open shop showing <paramref name="look"/> as the pending choice.</summary>
    public void DebugPreview(PlayerAppearance look)
    {
        _hud.DebugWardrobePreview(look);
        Apply(_hud.WardrobeLook);
    }

    /// <summary>Route one frame of input to the open screen.</summary>
    public void Update(in PlayerIntent intent)
    {
        switch (_hud.UpdateWardrobe(intent))
        {
            case WardrobeEvent.Changed:
                Apply(_hud.WardrobeLook);
                break;
            case WardrobeEvent.Confirm:
                Confirm();
                break;
            case WardrobeEvent.Cancel:
                Close();
                break;
        }
    }

    /// <summary>Close from outside (title screen, arrest): a shop visit is undone, the creator keeps what was picked.</summary>
    public void Close()
    {
        if (!_hud.IsWardrobeOpen)
            return;
        _hud.CloseWardrobe();
        if (_creating)
        {
            Look = _hud.WardrobeLook;
            _creating = false;
            return;
        }

        Apply(Look);
    }

    private void Confirm()
    {
        var before = _hud.WardrobeOriginal;
        var after = _hud.WardrobeLook;
        var total = _hud.WardrobeTotal;
        if (!_creating && !_wallet.TrySpend(total))
            return;

        _hud.CloseWardrobe();
        Look = after;
        Apply(Look);
        if (_creating)
        {
            _creating = false;
            Created?.Invoke();
            return;
        }

        if (after == before)
            return;
        _hud.Toast(new HudToast(total > 0 ? $"Paid ${total}. New look." : "New look.", "ui_coin"));
        LookChanged?.Invoke(_playerId);
    }

    private void Apply(PlayerAppearance look)
    {
        if (!_composer.Apply(_playerId, look))
            _log($"Appearance: missing layer sprites for {look}");
    }
}
