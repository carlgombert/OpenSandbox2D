using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using OpenSandbox2D.Art;
using OpenSandbox2D.ArtStudio.ViewModels;
using OpenSandbox2D.ArtStudio.Views;

namespace OpenSandbox2D.ArtStudio;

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
