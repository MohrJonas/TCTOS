using Avalonia.Controls;
using TCTOS.GUI.ViewModels;

namespace TCTOS.GUI.Dialogs;

public partial class ChooseDialog : Window
{
    public ChooseDialog(ChooseDialogViewModel vm)
    {
        DataContext = vm;
        InitializeComponent();
        vm.CloseRequested += result => Close(result);
    }
}
