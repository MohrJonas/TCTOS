using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using TCTOS.GUI.Services;

namespace TCTOS.GUI.ViewModels;

public abstract class DaemonViewModel : ViewModelBase
{
    private string _statusText = "";
    private bool _statusIsError;

    protected DaemonViewModel(DaemonClient daemon, IDialogs dialogs)
    {
        Daemon = daemon;
        Dialogs = dialogs;
    }

    protected DaemonClient Daemon { get; }
    protected IDialogs Dialogs { get; }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool StatusIsError
    {
        get => _statusIsError;
        private set => SetProperty(ref _statusIsError, value);
    }

    public bool HasStatus => !string.IsNullOrEmpty(StatusText);

    protected void SetStatus(string text, bool isError = false)
    {
        StatusText = text;
        StatusIsError = isError;
        OnPropertyChanged(nameof(HasStatus));
    }

    protected void ShowError(string text) => SetStatus(text, true);

    protected bool Check(string? error, string? success = null)
    {
        if (error is not null)
        {
            ShowError(error);
            return false;
        }

        if (success is not null) SetStatus(success);
        return true;
    }

    protected bool Require([NotNullWhen(true)] object? item, string what)
    {
        if (item is not null) return true;
        SetStatus($"Select {what} first.");
        return false;
    }

    protected static void ReplaceAll<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items) target.Add(item);
    }

    protected async Task RunSafely(Func<Task> body)
    {
        try
        {
            await body();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    protected RelayCommand Command(Func<Task> body, Func<bool>? canExecute = null)
    {
        Func<Task> run = () => RunSafely(body);
        return new RelayCommand(run, canExecute);
    }

    protected RelayCommand<T> ItemCommand<T>(Func<T, Task> body) =>
        new(item => RunSafely(() => body(item)));
}
