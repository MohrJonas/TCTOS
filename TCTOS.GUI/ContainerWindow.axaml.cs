using Avalonia.Controls;
using TCTOS.GUI.ViewModels;

namespace TCTOS.GUI;

public partial class ContainerWindow : Window
{
    public ContainerWindow(ContainerViewModel vm)
    {
        DataContext = vm;
        InitializeComponent();
        vm.CloseRequested += () => Close();
        Opened += async (_, _) =>
        {
            await vm.RefreshAsync();
        };
    }
}
