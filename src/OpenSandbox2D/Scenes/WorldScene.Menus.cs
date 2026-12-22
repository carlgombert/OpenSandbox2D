using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Scenes;

/// <summary>Menu clicks from the HUD, applied by the host for the local player.</summary>
public sealed partial class WorldScene
{
    /// <summary>Set by a click on the interact prompt; consumed by the next free-roam update.</summary>
    private bool _queuedInteract;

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
            case MenuVerb.SellFish when action.Id is { } fishKey:
                if (_fishBuyerMode)
                    SellFish(fishKey);
                break;
            case MenuVerb.Board when action.Id is { } dest:
                BoardTo(dest);
                break;
            case MenuVerb.DecorPick when action.Id is { } piece:
                if (_decorEditor is not null && _decorEditor.PickFromBag(piece))
                    _sfx?.Play(WorldSfx.DecorLift);
                break;
            case MenuVerb.DecorTurn:
                if (_decorEditor?.Held is not null)
                {
                    _decorEditor.Rotate();
                    _sfx?.Play(WorldSfx.DecorRotate);
                }
                break;
            case MenuVerb.DecorStore:
                if (_decorEditor is not null)
                {
                    if (_decorEditor.Store())
                    {
                        _sfx?.Play(WorldSfx.DecorStore);
                    }
                    else
                    {
                        _sfx?.Play(WorldSfx.UiError);
                        _events.Publish(new HudToast("Bag is full", "ui_bag"));
                    }
                }
                PersistIfDirty();
                break;
            case MenuVerb.ToggleDecorate:
                RoomToggle();
                break;
            case MenuVerb.Interact:
                _queuedInteract = true;
                break;
            case MenuVerb.Surrender:
                TrySurrenderToPolice();
                break;
        }
    }

    private void CloseMenus()
    {
        var closeGeneric = _shopMode || _slotsMode || _ticketMode;
        if (_readMode)
            CloseRead();
        if (_vendorMode)
            CloseVendor();
        if (_fishBuyerMode)
            CloseFishBuyer();
        _shopMode = false;
        _slotsMode = false;
        _ticketMode = false;
        _ticketFrom = null;
        if (closeGeneric)
            _sfx?.Play(WorldSfx.UiClose);
    }

    private void BuyFromShop(string id)
    {
        if (_shop is null || _furniture is null || !_furniture.TryGet(id, out var def))
            return;
        if (!IsShopOpenNow())
        {
            _shopMode = false;
            _shopClosedTimer = 2.5f;
            _sfx?.Play(WorldSfx.UiError);
            return;
        }

        if (!_inventory.CanFit(id))
        {
            _sfx?.Play(WorldSfx.UiError);
            _events.Publish(new HudToast("Bag is full", "ui_bag"));
        }
        else if (!_wallet.CanAfford(def.Price))
        {
            _sfx?.Play(WorldSfx.UiError);
            _events.Publish(new HudToast($"Need ${def.Price}", "ui_coin"));
        }
        else if (ShopPurchase.TryBuy(_shop, _furniture, _wallet, _inventory, id, _calendar?.CurrentSeason))
        {
            _sfx?.Play(WorldSfx.CoinPickup);
            _events.Publish(new PurchaseEvent(_player.PlayerId, id, def.Price, PurchaseSource.FurnitureShop));
            _events.Publish(new MarketGameEvent("shop_purchase", _map.Id));
        }
    }
}
