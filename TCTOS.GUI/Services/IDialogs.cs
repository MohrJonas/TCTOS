using TCTOS.GUI.ViewModels;

namespace TCTOS.GUI.Services;

public interface IDialogs
{
    Task<bool> Confirm(string title, string message, string confirmText, bool danger);

    Task<string[]?> Form(string title, string message, IEnumerable<FormFieldItem> fields, string confirmText);

    Task<string?> Prompt(string title, string label, string initial, string confirmText);

    Task<string?> Choose(string title, string message, IReadOnlyList<string> options, string confirmText);

    Task<string?> EditText(string title, string text);

    Task<bool> CreateContainer(Func<CreateContainerRequest, Task<string?>> submit);

    Task<bool> CreateSnapshot(string defaultName, Func<string, Task<string?>> submit);

    Task<AddAclRuleRequest?> AddAclRule();

    Task<bool> Doctor(Func<Task<string?>> run);

    void OpenContainer(string name, Action onClosed);
}
