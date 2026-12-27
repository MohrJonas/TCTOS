using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using TCTOS.GUI.Services;
using TCTOS.GUI.ViewModels;

namespace TCTOS.GUI;

public partial class MainWindow : Window
{
    public MainWindow(DaemonClient daemon)
    {
        var vm = new MainViewModel(daemon, new WindowDialogs(this, daemon));
        DataContext = vm;
        InitializeComponent();
        Opened += async (_, _) =>
        {
            await vm.RefreshAsync();
        };
    }

    private void ContainersList_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is not null) return;

        if (DataContext is MainViewModel { SelectedContainer: not null } vm)
            vm.OpenContainerCommand.Execute(null);
    }
}
