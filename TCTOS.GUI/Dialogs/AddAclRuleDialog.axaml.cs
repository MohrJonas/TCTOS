using Avalonia.Controls;
using TCTOS.GUI.ViewModels;

namespace TCTOS.GUI.Dialogs;

public partial class AddAclRuleDialog : Window
{
    public AddAclRuleDialog(AddAclRuleDialogViewModel vm)
    {
        DataContext = vm;
        InitializeComponent();
        vm.CloseRequested += result => Close(result);
    }
}
