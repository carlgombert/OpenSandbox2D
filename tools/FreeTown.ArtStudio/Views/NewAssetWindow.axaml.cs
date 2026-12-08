using Avalonia.Controls;
using FreeTown.ArtStudio.ViewModels;

namespace FreeTown.ArtStudio.Views;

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
