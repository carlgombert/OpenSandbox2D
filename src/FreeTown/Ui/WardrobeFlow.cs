using FreeTown.Core;
using FreeTown.Looks;
using FreeTown.Rendering;

namespace FreeTown.Ui;

/// <summary>
/// The local player's look: loads it from the saves folder, recomposes the player sprite while
/// the wardrobe is open, and saves when it closes. Keeps the wardrobe plumbing out of Game1.
/// </summary>
public sealed class WardrobeFlow
{
    private readonly GameHud _hud;
    private readonly PlayerLookComposer _composer;
    private readonly LookCatalog _catalog;
    private readonly string _path;
    private readonly int _playerId;
    private readonly Action<string> _log;
    private PlayerAppearance _lookOnOpen;

    /// <summary>Raised when the player closes the wardrobe with a different appearance (used for disguise heat bonus).</summary>
    public event Action<int>? LookChanged;

    public WardrobeFlow(GameHud hud, PlayerLookComposer composer, LookCatalog catalog, string savesDir, int playerId, Action<string> log)
    {
        _hud = hud;
        _composer = composer;
        _catalog = catalog;
        _path = AppearanceStore.PathFor(savesDir);
        _playerId = playerId;
        _log = log;
        Look = AppearanceStore.TryLoad(_path, playerId, out var saved) ? catalog.Normalize(saved) : catalog.Default;
        _lookOnOpen = Look;
        Apply(Look);
    }

    public PlayerAppearance Look { get; private set; }

    public bool IsOpen => _hud.IsWardrobeOpen;

    public void Open()
    {
        _lookOnOpen = Look;
        _hud.OpenWardrobe(Look, PlayerLookComposer.SpriteIdFor(_playerId));
    }

    /// <summary>Route one frame of input to the open wardrobe.</summary>
    public void Update(in PlayerIntent intent)
    {
        switch (_hud.UpdateWardrobe(intent))
        {
            case WardrobeEvent.Changed:
                Apply(_hud.WardrobeLook);
                break;
            case WardrobeEvent.Close:
                Close();
                break;
        }
    }

    public void Close()
    {
        if (!_hud.IsWardrobeOpen)
            return;
        _hud.CloseWardrobe();
        Look = _hud.WardrobeLook;
        if (Look != _lookOnOpen)
            LookChanged?.Invoke(_playerId);
        try
        {
            AppearanceStore.Save(_path, _playerId, Look);
        }
        catch (IOException e)
        {
            _log($"Appearance: cannot save ({e.Message})");
        }
    }

    private void Apply(PlayerAppearance look)
    {
        if (!_composer.Apply(_playerId, look))
            _log($"Appearance: missing layer sprites for {look}");
    }
}
