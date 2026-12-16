using Avalonia.Controls;
using OpenSandbox2D.ArtStudio.ViewModels;

namespace OpenSandbox2D.ArtStudio.Views;

public partial class NewAssetWindow : Window
{
    public NewAssetWindow()
    {
        InitializeComponent();
    }

    public NewAssetWindow(NewAssetViewModel vm) : this()
    {
        DataContext = vm;
        vm.CloseRequested += (_, confirmed) => Close(confirmed);
    }
}
