using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using OpenSandbox2D.Art;

namespace OpenSandbox2D.ArtStudio.Controls;

public sealed class MapPreviewControl : Control
{
    public static readonly StyledProperty<MapDocument?> MapProperty =
        AvaloniaProperty.Register<MapPreviewControl, MapDocument?>(nameof(Map));

    public static readonly StyledProperty<TilePreviewCatalog?> CatalogProperty =
        AvaloniaProperty.Register<MapPreviewControl, TilePreviewCatalog?>(nameof(Catalog));

    public static readonly StyledProperty<PropPreviewCatalog?> PropsProperty =
        AvaloniaProperty.Register<MapPreviewControl, PropPreviewCatalog?>(nameof(Props));

    public static readonly StyledProperty<OverlayPreviewCatalog?> OverlaysProperty =
        AvaloniaProperty.Register<MapPreviewControl, OverlayPreviewCatalog?>(nameof(Overlays));

    public static readonly StyledProperty<int> ZoomProperty =
        AvaloniaProperty.Register<MapPreviewControl, int>(nameof(Zoom), 2);

    public static readonly StyledProperty<bool> ShowCollisionProperty =
        AvaloniaProperty.Register<MapPreviewControl, bool>(nameof(ShowCollision), false);

    public static readonly StyledProperty<IReadOnlyList<NpcEntry>?> NpcsProperty =
        AvaloniaProperty.Register<MapPreviewControl, IReadOnlyList<NpcEntry>?>(nameof(Npcs));

    public static readonly StyledProperty<string?> SelectedNpcIdProperty =
        AvaloniaProperty.Register<MapPreviewControl, string?>(nameof(SelectedNpcId));

    public static readonly StyledProperty<MapTileSelection?> TileSelectionProperty =
        AvaloniaProperty.Register<MapPreviewControl, MapTileSelection?>(nameof(TileSelection));

    public static readonly StyledProperty<int> SelectedPropIndexProperty =
        AvaloniaProperty.Register<MapPreviewControl, int>(nameof(SelectedPropIndex), -1);

    private WriteableBitmap? _bitmap;
    private int _bw, _bh;

    public MapPreviewControl()
    {
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    public MapDocument? Map
    {
        get => GetValue(MapProperty);
        set => SetValue(MapProperty, value);
    }

    public TilePreviewCatalog? Catalog
    {
        get => GetValue(CatalogProperty);
        set => SetValue(CatalogProperty, value);
    }

    public PropPreviewCatalog? Props
    {
        get => GetValue(PropsProperty);
        set => SetValue(PropsProperty, value);
    }

    public OverlayPreviewCatalog? Overlays
    {
        get => GetValue(OverlaysProperty);
        set => SetValue(OverlaysProperty, value);
    }

    public int Zoom
    {
        get => GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    public bool ShowCollision
    {
        get => GetValue(ShowCollisionProperty);
        set => SetValue(ShowCollisionProperty, value);
    }

    public IReadOnlyList<NpcEntry>? Npcs
    {
        get => GetValue(NpcsProperty);
        set => SetValue(NpcsProperty, value);
    }

    public string? SelectedNpcId
    {
        get => GetValue(SelectedNpcIdProperty);
        set => SetValue(SelectedNpcIdProperty, value);
    }

    public MapTileSelection? TileSelection
    {
        get => GetValue(TileSelectionProperty);
        set => SetValue(TileSelectionProperty, value);
    }

    public int SelectedPropIndex
    {
        get => GetValue(SelectedPropIndexProperty);
        set => SetValue(SelectedPropIndexProperty, value);
    }

    public event EventHandler<GridPointerArgs>? TilePressed;
    public event EventHandler<GridPointerArgs>? TileMoved;
    public event EventHandler? TileReleased;

    static MapPreviewControl()
    {
        AffectsRender<MapPreviewControl>(
            MapProperty, CatalogProperty, PropsProperty, OverlaysProperty, ZoomProperty, ShowCollisionProperty,
            NpcsProperty, SelectedNpcIdProperty, TileSelectionProperty, SelectedPropIndexProperty);
        AffectsMeasure<MapPreviewControl>(MapProperty, ZoomProperty);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Map is null)
            return new Size(320, 240);
        var z = Math.Max(1, Zoom);
        var ts = Map.TileSize;
        return new Size(Map.Width * ts * z, Map.Height * ts * z);
    }

    public override void Render(DrawingContext context)
    {
        var map = Map;
        var catalog = Catalog;
        if (map is null || catalog is null)
            return;

        var z = Math.Max(1, Zoom);
        var ts = map.TileSize;
        var pw = map.Width * ts;
        var ph = map.Height * ts;
        EnsureBitmap(pw, ph);
        Rebuild(map, catalog, Props, Overlays);
        if (_bitmap is not null)
        {
            using (context.PushRenderOptions(new RenderOptions
                   {
                       BitmapInterpolationMode = BitmapInterpolationMode.None,
                       EdgeMode = EdgeMode.Aliased
                   }))
            {
                context.DrawImage(
                    _bitmap,
                    new Rect(0, 0, pw, ph),
                    new Rect(0, 0, pw * z, ph * z));
            }
        }

        if (ShowCollision)
        {
            var brush = new SolidColorBrush(Color.FromArgb(90, 220, 48, 48));
            for (var ty = 0; ty < map.Height; ty++)
            for (var tx = 0; tx < map.Width; tx++)
            {
                if (!map.GetSolid(tx, ty))
                    continue;
                context.FillRectangle(brush, new Rect(tx * ts * z, ty * ts * z, ts * z, ts * z));
            }
        }

        // Prop solid hitboxes (pixel AABB), always visible for solid placements when catalog present.
        if (Props is not null)
        {
            var fill = new SolidColorBrush(Color.FromArgb(80, 220, 40, 40));
            var stroke = new Pen(new SolidColorBrush(Color.FromArgb(220, 255, 70, 70)), Math.Max(1, z * 0.5));
            for (var i = 0; i < map.Objects.Count; i++)
            {
                var obj = map.Objects[i];
                if (!Props.TryGet(obj.PropId, out var def))
                    continue;

                if (obj.Solid)
                {
                    var hb = def.Hitbox;
                    var ox = (obj.X - def.AnchorX + hb.X) * z;
                    var oy = (obj.Y - def.AnchorY + hb.Y) * z;
                    var rect = new Rect(ox, oy, hb.W * z, hb.H * z);
                    context.FillRectangle(fill, rect);
                    context.DrawRectangle(stroke, rect);
                }

                if (i == SelectedPropIndex)
                {
                    var left = (obj.X - def.AnchorX) * z;
                    var top = (obj.Y - def.AnchorY) * z;
                    var sel = new Pen(new SolidColorBrush(Color.FromArgb(240, 80, 200, 255)), Math.Max(1.5, z * 0.75));
                    context.DrawRectangle(sel, new Rect(left, top, def.Width * z, def.Height * z));
                }
            }
        }

        if (TileSelection is { } tileSel)
        {
            var selFill = new SolidColorBrush(Color.FromArgb(55, 80, 160, 255));
            var selStroke = new Pen(new SolidColorBrush(Color.FromArgb(230, 120, 190, 255)), Math.Max(1, z * 0.6));
            var rect = new Rect(
                tileSel.X * ts * z,
                tileSel.Y * ts * z,
                tileSel.W * ts * z,
                tileSel.H * ts * z);
            context.FillRectangle(selFill, rect);
            context.DrawRectangle(selStroke, rect);
        }

        // Spawn marker
        context.FillRectangle(
            Brushes.Gold,
            new Rect(map.SpawnX * ts * z + ts * z / 4, map.SpawnY * ts * z + ts * z / 4, ts * z / 2, ts * z / 2));

        if (Npcs is null || Npcs.Count == 0)
            return;

        foreach (var npc in Npcs)
        {
            var selected = string.Equals(npc.Id, SelectedNpcId, StringComparison.OrdinalIgnoreCase);
            var fill = npc.IsInteractable
                ? new SolidColorBrush(selected
                    ? Color.FromArgb(220, 80, 200, 255)
                    : Color.FromArgb(180, 60, 160, 220))
                : new SolidColorBrush(selected
                    ? Color.FromArgb(220, 255, 120, 60)
                    : Color.FromArgb(180, 220, 90, 40));
            var rect = new Rect(npc.X * ts * z + z, npc.Y * ts * z + z, Math.Max(2, ts * z - 2 * z), Math.Max(2, ts * z - 2 * z));
            context.FillRectangle(fill, rect);
            context.DrawRectangle(
                new Pen(selected ? Brushes.White : Brushes.Black, Math.Max(1, z * 0.5)),
                rect);
        }
    }

    public void InvalidateMap() => InvalidateVisual();

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (TryMap(e.GetPosition(this), out var args))
        {
            e.Pointer.Capture(this);
            TilePressed?.Invoke(this, args);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this && TryMap(e.GetPosition(this), out var args))
            TileMoved?.Invoke(this, args);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer.Captured == this)
        {
            e.Pointer.Capture(null);
            TileReleased?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool TryMap(Point p, out GridPointerArgs args)
    {
        args = new GridPointerArgs(0, 0);
        if (Map is null)
            return false;
        var z = Math.Max(1, Zoom);
        var worldX = (float)(p.X / z);
        var worldY = (float)(p.Y / z);
        var cell = Map.TileSize;
        var tx = (int)(worldX / cell);
        var ty = (int)(worldY / cell);
        var maxW = Map.Width * cell;
        var maxH = Map.Height * cell;
        if (worldX < 0 || worldY < 0 || worldX >= maxW || worldY >= maxH)
            return false;
        args = new GridPointerArgs(tx, ty, worldX, worldY);
        return true;
    }

    private void EnsureBitmap(int w, int h)
    {
        if (_bitmap is not null && _bw == w && _bh == h)
            return;
        _bitmap?.Dispose();
        _bitmap = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        _bw = w;
        _bh = h;
    }

    private unsafe void Rebuild(
        MapDocument map,
        TilePreviewCatalog catalog,
        PropPreviewCatalog? props,
        OverlayPreviewCatalog? overlays)
    {
        if (_bitmap is null)
            return;

        int TileAt(int x, int y) => map.GetTile(x, y);
        using var fb = _bitmap.Lock();
        var ptr = (uint*)fb.Address.ToPointer();
        var stride = fb.RowBytes / 4;
        var night = catalog.Palette.Named("night").ToBgraPremul();

        for (var y = 0; y < _bh; y++)
        for (var x = 0; x < _bw; x++)
            ptr[y * stride + x] = night;

        for (var ty = 0; ty < map.Height; ty++)
        for (var tx = 0; tx < map.Width; tx++)
        {
            var terrain = map.GetTile(tx, ty);
            if (!catalog.TryBakeAt(terrain, tx, ty, TileAt, map.Width, map.Height, out var pixels, out var size))
            {
                // Flat fallback from tile kind palette if bake fails
                var fallback = catalog.Palette.Named("slate").ToBgraPremul();
                for (var py = 0; py < map.TileSize; py++)
                for (var px = 0; px < map.TileSize; px++)
                    ptr[(ty * map.TileSize + py) * stride + (tx * map.TileSize + px)] = fallback;
                continue;
            }

            for (var py = 0; py < size && py < map.TileSize; py++)
            for (var px = 0; px < size && px < map.TileSize; px++)
            {
                var c = pixels[py * size + px];
                if (c.A == 0)
                    continue;
                ptr[(ty * map.TileSize + py) * stride + (tx * map.TileSize + px)] = c.ToBgraPremul();
            }

            if (overlays is null)
                continue;

            foreach (var overlayId in overlays.CollectEdgeOverlayIds(
                         TileAt, map.Width, map.Height, tx, ty, terrain))
            {
                BlitOverlay(ptr, stride, overlays, overlayId, tx * map.TileSize, ty * map.TileSize);
            }
        }

        // Facade windows / decor (may be wider than one tile).
        if (overlays is not null)
        {
            foreach (var decor in map.FacadeDecor)
            {
                BlitOverlay(
                    ptr,
                    stride,
                    overlays,
                    decor.Id,
                    decor.X * map.TileSize,
                    decor.Y * map.TileSize);
            }
        }

        if (props is null || map.Objects.Count == 0)
            return;

        foreach (var obj in map.Objects.OrderBy(o => o.Y).ThenBy(o => o.X))
        {
            if (!props.TryBake(obj.PropId, out var propPixels, out var def))
                continue;

            var originX = (int)MathF.Round(obj.X - def.AnchorX);
            var originY = (int)MathF.Round(obj.Y - def.AnchorY);
            for (var py = 0; py < def.Height; py++)
            for (var px = 0; px < def.Width; px++)
            {
                var c = propPixels[py * def.Width + px];
                if (c.A == 0)
                    continue;
                var dx = originX + px;
                var dy = originY + py;
                if (dx < 0 || dy < 0 || dx >= _bw || dy >= _bh)
                    continue;
                ptr[dy * stride + dx] = c.ToBgraPremul();
            }
        }
    }

    private unsafe void BlitOverlay(
        uint* ptr,
        int stride,
        OverlayPreviewCatalog overlays,
        string id,
        int originX,
        int originY)
    {
        if (!overlays.TryBake(id, out var pixels, out var w, out var h))
            return;

        for (var py = 0; py < h; py++)
        for (var px = 0; px < w; px++)
        {
            var c = pixels[py * w + px];
            if (c.A == 0)
                continue;
            var dx = originX + px;
            var dy = originY + py;
            if (dx < 0 || dy < 0 || dx >= _bw || dy >= _bh)
                continue;
            ptr[dy * stride + dx] = c.ToBgraPremul();
        }
    }
}
