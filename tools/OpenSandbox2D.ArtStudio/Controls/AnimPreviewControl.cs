using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenSandbox2D.Art;

namespace OpenSandbox2D.ArtStudio.Controls;

/// <summary>Plays one direction of a character sheet as a walk-cycle preview.</summary>
public sealed class AnimPreviewControl : Control
{
    public static readonly StyledProperty<CharGrid?> SheetProperty =
        AvaloniaProperty.Register<AnimPreviewControl, CharGrid?>(nameof(Sheet));

    public static readonly StyledProperty<PaletteTable?> PaletteProperty =
        AvaloniaProperty.Register<AnimPreviewControl, PaletteTable?>(nameof(Palette));

    public static readonly StyledProperty<CharacterSheetLayout?> LayoutProperty =
        AvaloniaProperty.Register<AnimPreviewControl, CharacterSheetLayout?>(nameof(Layout));

    public static readonly StyledProperty<int> DirIndexProperty =
        AvaloniaProperty.Register<AnimPreviewControl, int>(nameof(DirIndex));

    public static readonly StyledProperty<bool> IsPlayingProperty =
        AvaloniaProperty.Register<AnimPreviewControl, bool>(nameof(IsPlaying));

    public static readonly StyledProperty<int> ZoomProperty =
        AvaloniaProperty.Register<AnimPreviewControl, int>(nameof(Zoom), 4);

    public static readonly StyledProperty<double> FrameSecondsProperty =
        AvaloniaProperty.Register<AnimPreviewControl, double>(nameof(FrameSeconds), 0.12);

    private readonly DispatcherTimer _timer;
    private int _frame;
    private WriteableBitmap? _bitmap;

    public AnimPreviewControl()
    {
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.12) };
        _timer.Tick += (_, _) =>
        {
            var layout = Layout;
            if (layout is null || !IsPlaying)
                return;
            _frame = layout.NextFrame(_frame);
            InvalidateVisual();
        };
    }

    public CharGrid? Sheet
    {
        get => GetValue(SheetProperty);
        set => SetValue(SheetProperty, value);
    }

    public PaletteTable? Palette
    {
        get => GetValue(PaletteProperty);
        set => SetValue(PaletteProperty, value);
    }

    public CharacterSheetLayout? Layout
    {
        get => GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    public int DirIndex
    {
        get => GetValue(DirIndexProperty);
        set => SetValue(DirIndexProperty, value);
    }

    public bool IsPlaying
    {
        get => GetValue(IsPlayingProperty);
        set => SetValue(IsPlayingProperty, value);
    }

    public int Zoom
    {
        get => GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    public double FrameSeconds
    {
        get => GetValue(FrameSecondsProperty);
        set => SetValue(FrameSecondsProperty, value);
    }

    static AnimPreviewControl()
    {
        AffectsRender<AnimPreviewControl>(
            SheetProperty, PaletteProperty, LayoutProperty, DirIndexProperty,
            IsPlayingProperty, ZoomProperty);
        AffectsMeasure<AnimPreviewControl>(LayoutProperty, ZoomProperty);
        IsPlayingProperty.Changed.AddClassHandler<AnimPreviewControl>((c, e) => c.OnPlayingChanged());
        FrameSecondsProperty.Changed.AddClassHandler<AnimPreviewControl>((c, e) => c.OnFrameSecondsChanged());
        LayoutProperty.Changed.AddClassHandler<AnimPreviewControl>((c, _) => c._frame = 0);
        DirIndexProperty.Changed.AddClassHandler<AnimPreviewControl>((c, _) => c._frame = 0);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var layout = Layout;
        var z = Math.Max(1, Zoom);
        if (layout is null)
            return new Size(64, 96);
        return new Size(layout.FrameWidth * z, layout.FrameHeight * z);
    }

    public override void Render(DrawingContext context)
    {
        var sheet = Sheet;
        var palette = Palette;
        var layout = Layout;
        if (sheet is null || palette is null || layout is null)
            return;

        var z = Math.Max(1, Zoom);
        var w = layout.FrameWidth * z;
        var h = layout.FrameHeight * z;
        context.FillRectangle(new SolidColorBrush(Color.FromRgb(18, 18, 24)), new Rect(0, 0, w, h));

        var frameIndex = IsPlaying ? _frame : 0;
        var frame = layout.ExtractFrame(sheet, DirIndex, frameIndex);
        var baked = frame.Bake(palette);
        EnsureBitmap(frame.Width, frame.Height);
        Blit(baked, frame.Width, frame.Height);
        if (_bitmap is null)
            return;

        using (context.PushRenderOptions(new RenderOptions
               {
                   BitmapInterpolationMode = BitmapInterpolationMode.None,
                   EdgeMode = EdgeMode.Aliased
               }))
        {
            context.DrawImage(
                _bitmap,
                new Rect(0, 0, frame.Width, frame.Height),
                new Rect(0, 0, w, h));
        }
    }

    private void OnPlayingChanged()
    {
        if (IsPlaying)
        {
            OnFrameSecondsChanged();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
            _frame = 0;
        }

        InvalidateVisual();
    }

    private void OnFrameSecondsChanged()
    {
        var seconds = FrameSeconds > 0.02 ? FrameSeconds : 0.12;
        _timer.Interval = TimeSpan.FromSeconds(seconds);
    }

    private void EnsureBitmap(int w, int h)
    {
        if (_bitmap is not null && _bitmap.PixelSize.Width == w && _bitmap.PixelSize.Height == h)
            return;
        _bitmap?.Dispose();
        _bitmap = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
    }

    private unsafe void Blit(Rgba[] pixels, int w, int h)
    {
        if (_bitmap is null)
            return;
        using var fb = _bitmap.Lock();
        var ptr = (uint*)fb.Address.ToPointer();
        var stride = fb.RowBytes / 4;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            ptr[y * stride + x] = pixels[y * w + x].ToBgraPremul();
    }
}
