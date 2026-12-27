using Avalonia.Controls;
using TCTOS.GUI.ViewModels;

namespace TCTOS.GUI.Dialogs;

public partial class CreateSnapshotDialog : Window
{
    public CreateSnapshotDialog(CreateSnapshotDialogViewModel vm)
    {
        DataContext = vm;
        InitializeComponent();
        vm.CloseRequested += result => Close(result);
    }
}
