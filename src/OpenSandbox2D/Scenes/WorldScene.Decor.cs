using OpenSandbox2D.Audio;
using OpenSandbox2D.Core;
using OpenSandbox2D.Decor;
using OpenSandbox2D.Entities;
using OpenSandbox2D.Rendering;
using OpenSandbox2D.Ui;
using OpenSandbox2D.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenSandbox2D.Scenes;

/// <summary>
/// Decorate mode: the mouse carries a piece, the footprint snaps to tiles and shows green or
/// red, clicking a placed piece lifts it, right-click turns, the tray stores. Rules live in
/// <see cref="DecorEditor"/> and <see cref="DecorLayout"/>; this part turns the map into a
/// <see cref="DecorRoom"/> and draws the result.
/// </summary>
public sealed partial class WorldScene
{
    private readonly DecorEditor? _decorEditor;
    private (int X, int Y)? _decorTarget;
    private PlaceCheck _decorCheck = PlaceCheck.Ok;
    private int _decorHover = -1;
    private HashSet<(int, int)>? _fixedWallArt;

    /// <summary>
    /// Office prestige 0..100 from what is placed here (each piece is worth a tenth of its price, at most 15),
    /// or null when this map is not an executive office. Feeds the owning company's morale, satisfaction and valuation.
    /// </summary>
    public int? DecorPrestigeScore()
    {
        if (_decor is null || _furniture is null ||
            !(_map.Id.StartsWith("office_", StringComparison.OrdinalIgnoreCase)))
            return null;
        var total = 0;
        foreach (var p in _decor.Placed)
        {
            if (_furniture.TryGet(p.FurnitureId, out var def))
                total += Math.Min(15, def.Price / 10);
        }
        return Math.Min(100, total);
    }

    /// <summary>
    /// The room's F action (also the clickable hint): decorate at home, the shop counter in the
    /// shop, blackjack in the bar. True when a casino table opened (the caller stops updating).
    /// </summary>
    private bool RoomToggle()
    {
        if (_decor is not null)
        {
            SetDecorate(!_decorateMode);
            _shopMode = false;
            _vendorMode = false;
            _blackjackMode = false;
            _rouletteMode = false;
            _slotsMode = false;
            return false;
        }

        if (_shop is not null && _furniture is not null)
        {
            TryToggleShop();
            _vendorMode = false;
            _blackjackMode = false;
            _rouletteMode = false;
            _slotsMode = false;
            return false;
        }

        if (_blackjack is not null)
        {
            OpenCasino(CasinoTableKind.Blackjack);
            return true;
        }

        return false;
    }

    private void SetDecorate(bool on)
    {
        var changed = _decorateMode != on;
        if (!on)
        {
            _decorEditor?.Cancel();
            PersistIfDirty();
        }

        _decorateMode = on;
        _decorTarget = null;
        _decorHover = -1;
        if (changed)
            _sfx?.Play(on ? WorldSfx.UiOpen : WorldSfx.UiClose);
    }

    private void PersistIfDirty()
    {
        if (_decorEditor is not { Dirty: true })
            return;
        _decorEditor.Dirty = false;
        PersistDecor();
    }

    // ------------------------------------------------------------------ room

    private DecorRoom BuildDecorRoom()
    {
        var ts = _map.TileSize;
        var reserved = new HashSet<(int, int)>();
        (int, int)? exit = null;
        foreach (var door in _map.Doors)
        {
            foreach (var (nx, ny) in new[] { (door.X, door.Y - 1), (door.X, door.Y + 1), (door.X - 1, door.Y), (door.X + 1, door.Y) })
            {
                if (!_map.InBounds(nx, ny) || BaseBlocked(nx, ny))
                    continue;
                reserved.Add((nx, ny));
                exit ??= (nx, ny);
            }
        }

        void Body(float x, float y, float w, float h)
        {
            for (var ty = (int)(y / ts); ty <= (int)((y + h - 0.01f) / ts); ty++)
            for (var tx = (int)(x / ts); tx <= (int)((x + w - 0.01f) / ts); tx++)
                reserved.Add((tx, ty));
        }

        Body(_player.X, _player.Y, Player.BodyWidth, Player.BodyHeight);
        foreach (var npc in _npcs)
            if (!npc.IsDead)
                Body(npc.X, npc.Y, Npc.BodyWidth, Npc.BodyHeight);

        var wallArt = FixedWallArt();
        var tile = PlayerTile;
        return new DecorRoom(
            _map.Width,
            _map.Height,
            isFloor: (x, y) => !BaseBlocked(x, y),
            isWallSlot: (x, y) => BaseBlocked(x, y) && _map.InBounds(x, y + 1) && !BaseBlocked(x, y + 1) &&
                                  !_map.TryGetDoor(x, y, out _) && !wallArt.Contains((x, y)),
            isReserved: (x, y) => reserved.Contains((x, y)),
            exit: exit,
            start: (tile.X, tile.Y));
    }

    /// <summary>Wall tiles already covered by the map's own pictures, windows and signs.</summary>
    private HashSet<(int, int)> FixedWallArt()
    {
        if (_fixedWallArt is not null)
            return _fixedWallArt;
        var ts = _map.TileSize;
        var taken = new HashSet<(int, int)>();
        foreach (var obj in _map.Objects)
        {
            if (obj.Solid || (int)obj.Y % ts != 0 || !_props.TryGet(obj.PropId, out var def, out _))
                continue;
            var row = (int)obj.Y / ts - 1;
            var left = obj.X - def.AnchorX;
            for (var tx = (int)MathF.Floor(left / ts); tx <= (int)MathF.Floor((left + def.Width - 1) / ts); tx++)
            {
                var center = tx * ts + ts / 2f;
                if (center >= left && center < left + def.Width)
                    taken.Add((tx, row));
            }
        }

        return _fixedWallArt = taken;
    }

    // ------------------------------------------------------------------ update

    private void UpdateDecorate(in PlayerIntent intent)
    {
        if (_decor is null || _furniture is null || _decorEditor is null)
            return;

        PointerWorld(intent, out var wx, out var wy);
        var room = BuildDecorRoom();
        Refresh(room, wx, wy);

        if (intent.Cancel)
        {
            if (_decorEditor.Held is not null)
            {
                _decorEditor.Cancel();
                _sfx?.Play(WorldSfx.UiClose);
            }
            else
            {
                SetDecorate(false);
            }
        }
        else if (intent.DecorRotate || intent.Undo)
        {
            if (_decorEditor.Held is not null)
            {
                _decorEditor.Rotate();
                _sfx?.Play(WorldSfx.DecorRotate);
            }
            else if (_decorHover >= 0)
            {
                var check = _decorEditor.RotatePlaced(_decorHover, room);
                _sfx?.Play(check == PlaceCheck.Ok ? WorldSfx.DecorRotate : WorldSfx.UiError);
            }
        }
        else if (intent.DecorRemove && _decorEditor.Held is null && _decorHover >= 0)
        {
            _decorEditor.Lift(_decorHover);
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
        else if (intent.Click || intent.Confirm)
        {
            if (_decorEditor.Held is not null && _decorTarget is { } t)
            {
                var check = _decorEditor.Drop(t.X, t.Y, room);
                _sfx?.Play(check == PlaceCheck.Ok ? WorldSfx.DecorPlace : WorldSfx.UiError);
            }
            else if (_decorEditor.Held is null && _decorHover >= 0)
            {
                if (_decorEditor.Lift(_decorHover))
                    _sfx?.Play(WorldSfx.DecorLift);
            }
        }

        Refresh(room, wx, wy);
        PersistIfDirty();
    }

    private void Refresh(DecorRoom room, float wx, float wy)
    {
        _decorHover = -1;
        _decorTarget = null;
        if (_decorEditor?.Held is { } held && _furniture!.TryGet(held.FurnitureId, out var def))
        {
            var t = TargetFor(def, held.Rotation, wx, wy, room);
            _decorTarget = t;
            _decorCheck = _decorEditor.Check(t.X, t.Y, room);
        }
        else
        {
            _decorHover = PickPlaced(wx, wy);
        }
    }

    /// <summary>Pointer in world pixels; without a mouse, the tile the player faces.</summary>
    private void PointerWorld(in PlayerIntent intent, out float wx, out float wy)
    {
        if (intent.PointerActive && TryVirtualToWorld(intent.PointerX, intent.PointerY, out wx, out wy))
            return;
        var ts = _map.TileSize;
        var tile = PlayerTile;
        var (dx, dy) = _player.Facing switch
        {
            Facing.North => (0, -1),
            Facing.South => (0, 1),
            Facing.West => (-1, 0),
            _ => (1, 0)
        };
        wx = (tile.X + dx + 0.5f) * ts;
        wy = (tile.Y + dy + 0.5f) * ts;
    }

    /// <summary>Top-left tile for a piece centred on the pointer; wall pieces snap to the nearest wall strip.</summary>
    private (int X, int Y) TargetFor(FurnitureDef def, int rotation, float wx, float wy, DecorRoom room)
    {
        var ts = _map.TileSize;
        def.Footprint(rotation, out var w, out var h);
        var tx = (int)MathF.Round(wx / ts - w / 2f);
        var ty = (int)MathF.Round(wy / ts - h / 2f);
        if (def.Placement != FurniturePlacement.Wall)
            return (tx, ty);

        // Snap to the nearest free wall strip a couple of columns either side of the pointer.
        var best = (tx, ty);
        var bestDist = float.MaxValue;
        var py = wy / ts;
        for (var x = tx - 2; x <= tx + 2; x++)
        for (var y = 0; y < _map.Height; y++)
        {
            if (!SlotRun(room, x, y, w))
                continue;
            var d = Math.Abs(x - tx) * 1.5f + Math.Abs(y + 0.5f - py);
            if (d < bestDist)
                (best, bestDist) = ((x, y), d);
        }

        return best;
    }

    private static bool SlotRun(DecorRoom room, int x, int y, int w)
    {
        for (var i = 0; i < w; i++)
            if (!room.IsWallSlot(x + i, y))
                return false;
        return true;
    }

    /// <summary>The placed piece whose sprite has a solid pixel under the pointer (front-most wins; rugs last).</summary>
    private int PickPlaced(float wx, float wy)
    {
        if (_decor is null || _furniture is null)
            return -1;
        var best = -1;
        var bestKey = float.MinValue;
        for (var i = 0; i < _decor.Placed.Count; i++)
        {
            var p = _decor.Placed[i];
            if (!_furniture.TryGet(p.FurnitureId, out var def))
                continue;
            var (view, flip) = def.ViewFor(p.Rotation);
            if (!_props.TryGet(view, out var pd, out _))
                continue;
            DecorLayout.WorldFeet(p, def, _map.TileSize, out var fx, out var fy);
            var left = flip ? fx - (pd.Width - pd.AnchorX) : fx - pd.AnchorX;
            var px = (int)MathF.Floor(wx - left);
            var py = (int)MathF.Floor(wy - (fy - pd.AnchorY));
            if (px < 0 || py < 0 || px >= pd.Width || py >= pd.Height)
                continue;
            if (flip)
                px = pd.Width - 1 - px;
            if (pd.Pixels[py * pd.Width + px].A == 0)
                continue;
            var key = def.Placement == FurniturePlacement.Rug ? fy - 10000f : fy;
            if (key > bestKey)
                (best, bestKey) = (i, key);
        }

        return best;
    }

    // ------------------------------------------------------------------ draw

    private void DrawRugs(SpriteBatch spriteBatch)
    {
        foreach (var prop in EnumerateProps())
            if (prop.Flat)
                DrawProp(spriteBatch, prop);
        if (_decorateMode && HeldGhost(out var ghost, out var tint, out var flat) && flat)
            DrawProp(spriteBatch, ghost, tint);
    }

    /// <summary>The held piece as a translucent sprite at the target tile.</summary>
    private bool HeldGhost(out MapProp ghost, out Color tint, out bool flat)
    {
        ghost = null!;
        tint = Color.White;
        flat = false;
        if (_decorEditor?.Held is not { } held || _decorTarget is not { } t || !_furniture!.TryGet(held.FurnitureId, out var def))
            return false;
        DecorLayout.WorldFeet(new PlacedFurniture(held.FurnitureId, t.X, t.Y, held.Rotation), def, _map.TileSize, out var fx, out var fy);
        var (view, flip) = def.ViewFor(held.Rotation);
        flat = def.Placement == FurniturePlacement.Rug;
        ghost = new MapProp(view, fx, fy, false) { FlipX = flip, Flat = flat };
        tint = _decorCheck == PlaceCheck.Ok ? Color.White * 0.85f : Palette.Named("salmon") * 0.75f;
        return true;
    }

    private void DrawDecorOverlay(SpriteBatch spriteBatch)
    {
        if (_decor is null || _furniture is null || _decorEditor is null)
            return;
        var ts = _map.TileSize;

        if (_decorEditor.Held is { } held && _decorTarget is { } t && _furniture.TryGet(held.FurnitureId, out var def))
        {
            var ok = _decorCheck == PlaceCheck.Ok;
            if (def.Placement == FurniturePlacement.Wall)
                DrawWallSlots(spriteBatch);
            def.Footprint(held.Rotation, out var w, out var h);
            var fill = Palette.Named(ok ? "signalgreen" : "signalred") * 0.3f;
            var edge = Palette.Named(ok ? "neongreen" : "salmon");
            for (var y = t.Y; y < t.Y + h; y++)
            for (var x = t.X; x < t.X + w; x++)
                TileBox(spriteBatch, x, y, fill, null);

            if (HeldGhost(out var ghost, out var tint, out var flat) && !flat)
                DrawProp(spriteBatch, ghost, tint);
            // The outline sits over the ghost so the footprint reads even under tall pieces.
            TileBox(spriteBatch, t.X, t.Y, Color.Transparent, edge, w, h);
            return;
        }

        if (_decorHover >= 0 && _decorHover < _decor.Placed.Count)
        {
            var p = _decor.Placed[_decorHover];
            if (_furniture.TryGet(p.FurnitureId, out var hd))
            {
                hd.Footprint(p.Rotation, out var w, out var h);
                TileBox(spriteBatch, p.TileX, p.TileY, Palette.Gold * 0.18f, Palette.Gold, w, h);
            }
        }
    }

    private void DrawWallSlots(SpriteBatch spriteBatch)
    {
        var room = BuildDecorRoom();
        for (var y = 0; y < _map.Height; y++)
        for (var x = 0; x < _map.Width; x++)
            if (room.IsWallSlot(x, y) && _decor!.IndexAt(x, y, FurniturePlacement.Wall) < 0)
                TileBox(spriteBatch, x, y, Palette.Named("lamplight") * 0.22f, Palette.Named("lamplight") * 0.5f);
    }

    private void TileBox(SpriteBatch sb, int tx, int ty, Color fill, Color? edge, int w = 1, int h = 1)
    {
        var ts = _map.TileSize;
        var x = PixelSnap.ToScreen(tx * ts, _camera.X);
        var y = PixelSnap.ToScreen(ty * ts, _camera.Y);
        var px = _sprites.WhitePixel;
        if (fill.A > 0)
            sb.Draw(px, new Rectangle(x, y, w * ts, h * ts), fill);
        if (edge is not { } e)
            return;
        sb.Draw(px, new Rectangle(x, y, w * ts, 1), e);
        sb.Draw(px, new Rectangle(x, y + h * ts - 1, w * ts, 1), e);
        sb.Draw(px, new Rectangle(x, y, 1, h * ts), e);
        sb.Draw(px, new Rectangle(x + w * ts - 1, y, 1, h * ts), e);
    }

    // ------------------------------------------------------------------ HUD

    private HudState CaptureDecor(HudState state)
    {
        var lines = new List<HudShopLine>();
        if (_furniture is not null)
        {
            foreach (var def in _furniture.Items)
            {
                var owned = _inventory.GetCount(def.Id);
                if (owned > 0)
                    lines.Add(new HudShopLine { ItemId = def.Id, Key = def.Id, NameEn = def.NameEn, Owned = owned, Category = def.Category });
            }
        }

        var held = _decorEditor?.Held;
        var heldDef = _decorEditor?.HeldDef;
        string? hover = null;
        if (held is null && _decorHover >= 0 && _decor is not null && _decorHover < _decor.Placed.Count &&
            _furniture!.TryGet(_decor.Placed[_decorHover].FurnitureId, out var hd))
            hover = hd.NameEn;

        string? problem = null;
        if (heldDef is not null && _decorCheck != PlaceCheck.Ok)
        {
            problem = _decorCheck switch
            {
                PlaceCheck.NeedsWall => "Hang it on the wall, just above the floor",
                PlaceCheck.Occupied => "Something is already there",
                PlaceCheck.BlocksWay => "That would block someone or the way to the door",
                _ => heldDef.Placement == FurniturePlacement.Rug ? "Rugs go on the floor" : "That has to stand on the floor"
            };
        }

        return state with
        {
            DecorLines = lines,
            DecorHeldId = held?.FurnitureId,
            DecorHeldCanTurn = heldDef?.CanRotate ?? false,
            DecorHeldLifted = held?.Origin is not null,
            DecorHoverEn = hover,
            DecorProblemEn = problem
        };
    }

    private HudState CaptureShop(HudState state)
    {
        var lines = new List<HudShopLine>();
        foreach (var id in _shop!.StockFor(_calendar?.CurrentSeason))
        {
            if (!_furniture!.TryGet(id, out var def))
                continue;
            def.Footprint(0, out var w, out var h);
            var size = def.Placement switch
            {
                FurniturePlacement.Wall => $"{w} tile{(w > 1 ? "s" : "")} wide · hangs on the wall",
                FurniturePlacement.Rug => $"{w}×{h} tiles · rug, furniture can stand on it",
                _ => $"{w}×{h} tiles{(def.CanRotate ? " · turns" : "")}"
            };
            lines.Add(new HudShopLine
            {
                ItemId = def.Id,
                Key = def.Id,
                NameEn = def.NameEn,
                Price = def.Price,
                Owned = _inventory.GetCount(def.Id),
                Placed = _decor?.Placed.Count(p => p.FurnitureId == def.Id) ?? 0,
                Category = def.Category,
                DescriptionEn = def.DescriptionEn,
                PropId = def.ViewFor(0).PropId,
                SizeEn = size,
                NoRoom = !_inventory.CanFit(def.Id)
            });
        }

        return state with { ShopTitleEn = _shop.NameEn, ShopLines = lines };
    }
}
