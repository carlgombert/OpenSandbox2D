using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FreeTown.Art;
using FreeTown.ArtStudio.ViewModels;
using FreeTown.ArtStudio.Views;

namespace FreeTown.ArtStudio;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var contentRoot = ContentRoot.Resolve();
            desktop.MainWindow = new MainWindow
            {
                DataContext = new StudioViewModel(contentRoot)
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
