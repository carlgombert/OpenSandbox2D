using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;
using OpenSandbox2D.Looks;
using OpenSandbox2D.Save;
using OpenSandbox2D.Scenes;

namespace OpenSandbox2D;

/// <summary>
/// The barber and the clothes shop: the spots on their maps, whether they are open, and opening
/// the wardrobe screen for a paid visit. Also the end of the character creator on a new game.
/// </summary>
public partial class Game1
{
    private void WireLookShops(WorldScene world)
    {
        var spots = _lookShops.OnMap(world.Map.Id)
            .Select(s => new WorldSpot(s.Id, s.SpotX, s.SpotY, s.Radius, s.PromptEn))
            .ToList();
        world.LookShopSpots = spots.Count == 0 ? null : () => spots;
    }

    private void OnLookShop(LookShopRequest request)
    {
        if (_wardrobe.IsOpen || _dialogue.IsActive || _cutscene.Active || !_lookShops.TryGet(request.ShopId, out var shop))
            return;
        var owner = shop.OwnerId is null ? null : _npcWorld.Find(shop.OwnerId);
        if (!ShopHours.IsOpen(shop, _clock.Hour, owner))
        {
            (_scenes.Current as WorldScene)?.ShowNotice(shop.ClosedEn);
            return;
        }

        if (_gameHud.IsBagOpen)
            DropFromBag(_gameHud.CloseBag());
        _sfx?.Play(Audio.WorldSfx.UiOpen, 0.8f);
        _wardrobe.OpenShop(shop);
        _log.Info($"Look shop {shop.Id}: opened");
    }

    /// <summary>The character creator closed on a new game: save the first slot and start the story.</summary>
    private void OnCharacterCreated()
    {
        _log.Info($"Character created: {_wardrobe.Look}");
        RememberLook();
        if (_activeSlot is { } slot)
            SaveGame(slot);                 // so Continue works from the first minute, with this look
        RunStory(seamless: false);          // story: the prologue beat, the train breaks down
    }

    /// <summary>
    /// Keep saves/appearance.json on the latest character, so joining a LAN game from the title
    /// screen shows you as the character you last played. Each save slot keeps its own look too.
    /// </summary>
    private void RememberLook()
    {
        try
        {
            AppearanceStore.Save(AppearanceStore.PathFor(_savesDir), 0, _wardrobe.Look);
        }
        catch (IOException e)
        {
            _log.Error($"Appearance: cannot save ({e.Message})");
        }
    }

    private static SavedAppearance ToSaved(PlayerAppearance look) => new()
    {
        Haircut = look.Haircut,
        HairColor = look.HairColor,
        Outfit = look.Outfit,
        Skin = look.Skin,
        Headgear = look.Headgear
    };

    private static PlayerAppearance FromSaved(SavedAppearance saved) =>
        new(saved.Haircut, saved.HairColor, saved.Outfit, saved.Skin,
            string.IsNullOrWhiteSpace(saved.Headgear) ? "none" : saved.Headgear);
}
