using Avalonia.Controls;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.GUI.Dialogs;
using TCTOS.GUI.ViewModels;
using TCTOS.Impls.Local;

namespace TCTOS.GUI.Services;

public sealed class WindowDialogs(Window owner, DaemonClient daemon) : IDialogs
{
    private const string ImagesIndexUrl = "https://images.linuxcontainers.org/streams/v1/index.json";

    public async Task<bool> Confirm(string title, string message, string confirmText, bool danger)
    {
        var vm = new MessageDialogViewModel(title, message, confirmText, danger);
        var result = await new MessageDialog(vm).ShowDialog<bool?>(owner);
        return result == true;
    }

    public async Task<string[]?> Form(string title, string message, IEnumerable<FormFieldItem> fields, string confirmText)
    {
        var vm = new FormDialogViewModel(title, message, fields, confirmText);
        var result = await new FormDialog(vm).ShowDialog<bool?>(owner);
        return result == true ? vm.Values : null;
    }

    public async Task<string?> Prompt(string title, string label, string initial, string confirmText)
    {
        var values = await Form(title, "", new[] { new FormFieldItem(label, initial, required: true) }, confirmText);
        return values?[0];
    }

    public async Task<string?> Choose(string title, string message, IReadOnlyList<string> options, string confirmText)
    {
        var vm = new ChooseDialogViewModel(title, message, options, confirmText);
        var result = await new ChooseDialog(vm).ShowDialog<bool?>(owner);
        return result == true ? vm.SelectedOption : null;
    }

    public async Task<string?> EditText(string title, string text)
    {
        var vm = new TextDialogViewModel(title, text);
        var result = await new TextDialog(vm).ShowDialog<bool?>(owner);
        return result == true ? vm.Text : null;
    }

    public async Task<bool> CreateContainer(Func<CreateContainerRequest, Task<string?>> submit)
    {
        var features = await daemon.CallAsync<FeatureDescriptor[]>(new ListAllFeaturesSocketMessage());
        if (!features.IsSuccess) throw new InvalidOperationException(features.Error);

        var vm = new CreateContainerDialogViewModel(
            features.Data ?? Array.Empty<FeatureDescriptor>(),
            new SimplestreamImagesFetcher(ImagesIndexUrl),
            submit);
        var result = await new CreateContainerDialog(vm).ShowDialog<bool?>(owner);
        return result == true;
    }

    public async Task<bool> CreateSnapshot(string defaultName, Func<string, Task<string?>> submit)
    {
        var vm = new CreateSnapshotDialogViewModel(defaultName, submit);
        var result = await new CreateSnapshotDialog(vm).ShowDialog<bool?>(owner);
        return result == true;
    }

    public async Task<bool> Doctor(Func<Task<string?>> run)
    {
        var vm = new DoctorDialogViewModel(run);
        var result = await new DoctorDialog(vm).ShowDialog<bool?>(owner);
        return result == true;
    }

    public async Task<AddAclRuleRequest?> AddAclRule()
    {
        var vm = new AddAclRuleDialogViewModel();
        var result = await new AddAclRuleDialog(vm).ShowDialog<bool?>(owner);
        return result == true ? vm.Result : null;
    }

    public void OpenContainer(string name, Action onClosed)
    {
        var window = new ContainerWindow(new ContainerViewModel(name, daemon, this));
        window.Closed += (_, _) => onClosed();
        window.Show(owner);
    }
}
