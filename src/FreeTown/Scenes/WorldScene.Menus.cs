using FreeTown.Core;
using FreeTown.Economy;

namespace FreeTown.Scenes;

/// <summary>Menu clicks from the HUD, applied by the host for the local player.</summary>
public sealed partial class WorldScene
{
    public void ApplyMenu(MenuAction action)
    {
        switch (action.Verb)
        {
            case MenuVerb.Close:
                CloseMenus();
                break;
            case MenuVerb.Buy when action.Id is { } id:
                if (_shopMode)
                    BuyFromShop(id);
                else if (_vendorMode)
                    BuyFromVendor(id);
                break;
            case MenuVerb.Board when action.Id is { } dest:
                BoardTo(dest);
                break;
            case MenuVerb.DecorPick when action.Id is { } piece:
                _decorEditor?.PickFromBag(piece);
                break;
            case MenuVerb.DecorTurn:
                _decorEditor?.Rotate();
                break;
            case MenuVerb.DecorStore:
                if (_decorEditor is not null && !_decorEditor.Store())
                    _events.Publish(new HudToast("Bag is full", "ui_bag"));
                PersistIfDirty();
                break;
            case MenuVerb.ToggleDecorate:
                RoomToggle();
                break;
        }
    }

    private void CloseMenus()
    {
        if (_readMode)
            CloseRead();
        if (_vendorMode)
            CloseVendor();
        _shopMode = false;
        _slotsMode = false;
        _ticketMode = false;
        _ticketFrom = null;
    }

    private void BuyFromShop(string id)
    {
        if (_shop is null || _furniture is null || !_furniture.TryGet(id, out var def))
            return;
        if (!IsShopOpenNow())
        {
            _shopMode = false;
            _shopClosedTimer = 2.5f;
            return;
        }

        if (!_inventory.CanFit(id))
            _events.Publish(new HudToast("Bag is full", "ui_bag"));
        else if (!_wallet.CanAfford(def.Price))
            _events.Publish(new HudToast($"Need ${def.Price}", "ui_coin"));
        else
            ShopPurchase.TryBuy(_shop, _furniture, _wallet, _inventory, id);
    }
}
