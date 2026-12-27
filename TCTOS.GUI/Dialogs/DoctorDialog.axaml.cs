using Avalonia.Controls;
using TCTOS.GUI.ViewModels;

namespace TCTOS.GUI.Dialogs;

public partial class DoctorDialog : Window
{
    public DoctorDialog(DoctorDialogViewModel vm)
    {
        DataContext = vm;
        InitializeComponent();
        vm.CloseRequested += result => Close(result);
        Closing += (_, e) => e.Cancel = vm.IsBusy;
        Opened += async (_, _) => await vm.RunAsync();
    }
}
