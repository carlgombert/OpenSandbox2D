using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OpenSandbox2D.ArtStudio.ViewModels;

namespace OpenSandbox2D.ArtStudio.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Opened += OnOpened;
        Closed += OnClosed;
    }

    private StudioViewModel? Vm => DataContext as StudioViewModel;

    private async void OnNewAssetClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is null)
            return;

        var draftVm = Vm.CreateNewAssetViewModel();
        var dialog = new NewAssetWindow(draftVm);
        var ok = await dialog.ShowDialog<bool>(this);
        if (!ok || draftVm.Result is null)
            return;

        Vm.ApplyNewAsset(draftVm.Result);
    }

    private async void OnNewAutotileTerrainClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is null)
            return;

        var draftVm = Vm.CreateNewAutotileTerrainViewModel();
        var dialog = new NewAssetWindow(draftVm);
        var ok = await dialog.ShowDialog<bool>(this);
        if (!ok || draftVm.Result is null)
            return;

        Vm.ApplyNewAsset(draftVm.Result);
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        if (Vm is null)
            return;
        GridView.PixelPressed += (_, a) => Vm.BeginPixel(a.X, a.Y);
        GridView.PixelMoved += (_, a) => Vm.ContinuePixel(a.X, a.Y);
        GridView.PixelReleased += (_, _) => Vm.EndPixel();
        PropView.PixelPressed += (_, a) => Vm.BeginPropPointer(a.X, a.Y);
        PropView.PixelMoved += (_, a) => Vm.ContinuePropPointer(a.X, a.Y);
        PropView.PixelReleased += (_, _) => Vm.EndPropPointer();
        MapView.TilePressed += (_, a) => Vm.BeginMapTile(a.X, a.Y, a.WorldX, a.WorldY);
        MapView.TileMoved += (_, a) => Vm.ContinueMapTile(a.X, a.Y, a.WorldX, a.WorldY);
        MapView.TileReleased += (_, _) => Vm.EndMapTile();
        ImportCropView.CropChanged += (_, _) => Vm.NotifyImportCropChanged();
        Vm.GridChanged += () => GridView.InvalidatePixels();
        Vm.PropGridChanged += () => PropView.InvalidatePixels();
        Vm.MapChanged += () => MapView.InvalidateMap();
    }

    private async void OnOpenImportPngClick(object? sender, RoutedEventArgs e)
    {
        if (Vm is null)
            return;

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open PNG",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("PNG images")
                {
                    Patterns = ["*.png"],
                    AppleUniformTypeIdentifiers = ["public.png"],
                    MimeTypes = ["image/png"]
                }
            ]
        });

        if (files.Count == 0)
            return;

        var path = files[0].TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            Vm.StatusText = "Could not resolve PNG path";
            return;
        }

        Vm.LoadImportPng(path);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
    }
}
