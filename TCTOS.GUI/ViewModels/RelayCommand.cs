using System.Windows.Input;

namespace TCTOS.GUI.ViewModels;

public sealed class RelayCommand : ICommand
{
    private readonly Action? _execute;
    private readonly Func<Task>? _executeAsync;
    private readonly Func<bool>? _canExecute;
    private bool _running;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public RelayCommand(Func<Task> executeAsync, Func<bool>? canExecute = null)
    {
        _executeAsync = executeAsync;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_running && (_canExecute?.Invoke() ?? true);

    public void Execute(object? parameter)
    {
        if (_executeAsync is not null) RunAsync(_executeAsync);
        else _execute?.Invoke();
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    private async void RunAsync(Func<Task> body)
    {
        _running = true;
        RaiseCanExecuteChanged();
        try
        {
            await body();
        }
        finally
        {
            _running = false;
            RaiseCanExecuteChanged();
        }
    }
}

public sealed class RelayCommand<T> : ICommand
{
    private readonly Func<T, Task> _execute;
    private bool _running;

    public RelayCommand(Func<T, Task> execute)
    {
        _execute = execute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_running && parameter is T;

    public void Execute(object? parameter)
    {
        if (parameter is T item) RunAsync(item);
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    private async void RunAsync(T item)
    {
        _running = true;
        RaiseCanExecuteChanged();
        try
        {
            await _execute(item);
        }
        finally
        {
            _running = false;
            RaiseCanExecuteChanged();
        }
    }
}
