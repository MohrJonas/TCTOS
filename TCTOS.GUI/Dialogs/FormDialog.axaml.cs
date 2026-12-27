using Avalonia.Controls;
using TCTOS.GUI.ViewModels;

namespace TCTOS.GUI.Dialogs;

public partial class FormDialog : Window
{
    public FormDialog(FormDialogViewModel vm)
    {
        DataContext = vm;
        InitializeComponent();
        vm.CloseRequested += result => Close(result);
    }
}
