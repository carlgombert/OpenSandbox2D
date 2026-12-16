using OpenSandbox2D.Economy;

namespace OpenSandbox2D.Decor;

/// <summary>A piece on the cursor: picked from the bag, or lifted off the floor (<see cref="Origin"/>).</summary>
public sealed record DecorHeld(string FurnitureId, int Rotation, PlacedFurniture? Origin);

/// <summary>
/// Decorate-mode rules: pick a piece from the bag or lift a placed one, carry it, turn it,
/// put it down, store it back in the bag, or cancel. Pure C#; the scene turns the pointer
/// into tiles and draws the result.
/// </summary>
public sealed class DecorEditor
{
    private readonly DecorLayout _layout;
    private readonly FurnitureCatalog _catalog;
    private readonly Inventory _inventory;

    public DecorHeld? Held { get; private set; }

    /// <summary>Set when the layout changed; the scene saves and rebakes, then clears it.</summary>
    public bool Dirty { get; set; }

    public DecorEditor(DecorLayout layout, FurnitureCatalog catalog, Inventory inventory)
    {
        _layout = layout;
        _catalog = catalog;
        _inventory = inventory;
    }

    public FurnitureDef? HeldDef => Held is { } h && _catalog.TryGet(h.FurnitureId, out var d) ? d : null;

    /// <summary>Take a piece out of the bag onto the cursor (it leaves the bag only when placed).</summary>
    public bool PickFromBag(string furnitureId)
    {
        if (Held?.Origin is not null || !_catalog.TryGet(furnitureId, out _) || !_inventory.Has(furnitureId))
            return false;
        Held = new DecorHeld(furnitureId, Held?.FurnitureId == furnitureId ? Held.Rotation : 0, null);
        return true;
    }

    /// <summary>Lift a placed piece so it can be moved.</summary>
    public bool Lift(int index)
    {
        if (Held is not null || index < 0 || index >= _layout.Placed.Count)
            return false;
        var p = _layout.TakeAt(index);
        Held = new DecorHeld(p.FurnitureId, p.Rotation, p);
        Dirty = true;
        return true;
    }

    public void Rotate()
    {
        if (Held is { } h && HeldDef is { CanRotate: true } def)
            Held = h with { Rotation = def.NextRotation(h.Rotation) };
    }

    /// <summary>Turn a placed piece where it stands.</summary>
    public PlaceCheck RotatePlaced(int index, DecorRoom room)
    {
        var p = _layout.Placed[index];
        if (!_catalog.TryGet(p.FurnitureId, out var def) || !def.CanRotate)
            return PlaceCheck.Occupied;
        var next = def.NextRotation(p.Rotation);
        var check = _layout.Check(p.FurnitureId, p.TileX, p.TileY, next, room, ignoreIndex: index);
        if (check != PlaceCheck.Ok)
            return check;
        _layout.ReplaceAt(index, p.WithRotation(next));
        Dirty = true;
        return PlaceCheck.Ok;
    }

    public PlaceCheck Check(int tileX, int tileY, DecorRoom room) =>
        Held is { } h ? _layout.Check(h.FurnitureId, tileX, tileY, h.Rotation, room) : PlaceCheck.NotFloor;

    /// <summary>
    /// Put the held piece down. A piece from the bag uses one from the bag and stays on the
    /// cursor while more are left, so a row of chairs is click, click, click.
    /// </summary>
    public PlaceCheck Drop(int tileX, int tileY, DecorRoom room)
    {
        if (Held is not { } h)
            return PlaceCheck.NotFloor;
        var check = Check(tileX, tileY, room);
        if (check != PlaceCheck.Ok)
            return check;
        if (h.Origin is null && !_inventory.TryTake(h.FurnitureId))
            return PlaceCheck.NotFloor;

        _layout.Add(new PlacedFurniture(h.FurnitureId, tileX, tileY, h.Rotation));
        Dirty = true;
        Held = h.Origin is null && _inventory.Has(h.FurnitureId) ? h : null;
        return PlaceCheck.Ok;
    }

    /// <summary>Put the held piece in the bag. False when the bag is full.</summary>
    public bool Store()
    {
        if (Held is not { } h)
            return false;
        if (h.Origin is not null && _inventory.Give(h.FurnitureId) > 0)
            return false;
        Held = null;
        return true;
    }

    /// <summary>Let go: a lifted piece goes back where it was, a bag piece stays in the bag.</summary>
    public void Cancel()
    {
        if (Held?.Origin is { } origin)
        {
            _layout.Add(origin);
            Dirty = true;
        }

        Held = null;
    }
}
