using System.Collections.ObjectModel;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.GUI.Services;
using TCTOS.Operations;

namespace TCTOS.GUI.ViewModels;

public sealed class ContainerViewModel : DaemonViewModel
{
    private readonly string _name;
    private int _selectedTabIndex;
    private ContainerItem? _info;
    private string _provisionText = "";
    private string? _selectedApplication;
    private string? _selectedBinary;
    private List<string> _allApplications = new();
    private List<string> _allBinaries = new();
    private string _applicationSearch = "";
    private string _binarySearch = "";
    private string _launchCommand = "";
    private string _launchArgs = "";
    private string _launchOutput = "";
    private bool _waitForExit = true;

    public ContainerViewModel(string containerName, DaemonClient daemon, IDialogs dialogs) : base(daemon, dialogs)
    {
        _name = containerName;

        StartCommand = Command(StartAsync);
        StopCommand = Command(StopAsync);
        DeleteCommand = Command(DeleteAsync);
        RefreshCommand = Command(RefreshAllAsync);

        ApplyFeaturesCommand = Command(ApplyFeaturesAsync);

        EditProvisionCommand = Command(EditProvisionAsync);
        ApplyProvisionCommand = Command(ApplyProvisionAsync);

        CreateSnapshotCommand = Command(CreateSnapshotAsync);
        RestoreSnapshotCommand = ItemCommand<SnapshotItem>(RestoreSnapshotAsync);
        DeleteSnapshotCommand = ItemCommand<SnapshotItem>(DeleteSnapshotAsync);

        AttachAclCommand = Command(AttachAclAsync);
        DetachAclCommand = ItemCommand<AclItem>(DetachAclAsync);

        ExportApplicationCommand = Command(ExportApplicationAsync);
        ExportBinaryCommand = Command(ExportBinaryAsync);

        RunCommand = Command(RunCommandAsync);
    }

    public event Action? CloseRequested;

    public string Name => _name;
    public string DisplayName => Format.ShortName(_name);
    public string Title => $"Container {_name}";

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set
        {
            if (SetProperty(ref _selectedTabIndex, value)) _ = RunSafely(RefreshCurrentAsync);
        }
    }

    public ContainerItem? Info
    {
        get => _info;
        private set
        {
            if (SetProperty(ref _info, value)) OnPropertyChanged(nameof(InfoStopped));
        }
    }

    public bool InfoStopped => Info is { IsRunning: false };

    public ObservableCollection<FeatureItem> Features { get; } = new();

    public string ProvisionText
    {
        get => _provisionText;
        private set => SetProperty(ref _provisionText, value);
    }

    public ObservableCollection<SnapshotItem> Snapshots { get; } = new();

    public ObservableCollection<AclItem> AttachedAcls { get; } = new();

    public ObservableCollection<string> Applications { get; } = new();

    public string? SelectedApplication
    {
        get => _selectedApplication;
        set => SetProperty(ref _selectedApplication, value);
    }

    public string ApplicationSearch
    {
        get => _applicationSearch;
        set
        {
            if (SetProperty(ref _applicationSearch, value)) FilterApplications();
        }
    }

    public ObservableCollection<string> Binaries { get; } = new();

    public string? SelectedBinary
    {
        get => _selectedBinary;
        set => SetProperty(ref _selectedBinary, value);
    }

    public string BinarySearch
    {
        get => _binarySearch;
        set
        {
            if (SetProperty(ref _binarySearch, value)) FilterBinaries();
        }
    }

    public string LaunchCommand
    {
        get => _launchCommand;
        set => SetProperty(ref _launchCommand, value);
    }

    public string LaunchArgs
    {
        get => _launchArgs;
        set => SetProperty(ref _launchArgs, value);
    }

    public bool WaitForExit
    {
        get => _waitForExit;
        set => SetProperty(ref _waitForExit, value);
    }

    public string LaunchOutput
    {
        get => _launchOutput;
        private set => SetProperty(ref _launchOutput, value);
    }

    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand ApplyFeaturesCommand { get; }
    public RelayCommand EditProvisionCommand { get; }
    public RelayCommand ApplyProvisionCommand { get; }
    public RelayCommand CreateSnapshotCommand { get; }
    public RelayCommand<SnapshotItem> RestoreSnapshotCommand { get; }
    public RelayCommand<SnapshotItem> DeleteSnapshotCommand { get; }
    public RelayCommand AttachAclCommand { get; }
    public RelayCommand<AclItem> DetachAclCommand { get; }
    public RelayCommand ExportApplicationCommand { get; }
    public RelayCommand ExportBinaryCommand { get; }
    public RelayCommand RunCommand { get; }

    public Task RefreshAsync() => RunSafely(RefreshAllAsync);

    private Task RefreshAllAsync() => Task.WhenAll(RefreshOverviewAsync(), RefreshCurrentAsync());

    private Task RefreshCurrentAsync() => SelectedTabIndex switch
    {
        1 => RefreshFeaturesAsync(),
        2 => RefreshProvisionAsync(),
        3 => RefreshSnapshotsAsync(),
        4 => RefreshAttachedAclsAsync(),
        5 => RefreshApplicationsAsync(),
        6 => RefreshBinariesAsync(),
        _ => Task.CompletedTask
    };

    private async Task RefreshOverviewAsync()
    {
        var result = await Daemon.CallAsync<Container[]>(new ListContainersSocketMessage());
        if (!Check(result.Error) || result.Data is null) return;

        var container = result.Data.FirstOrDefault(c => c.ContainerName == _name);
        if (container is null)
        {
            Info = null;
            ShowError($"Container {_name} not found.");
            return;
        }

        Info = new ContainerItem(container);
    }

    private async Task RefreshFeaturesAsync()
    {
        var all = await Daemon.CallAsync<FeatureDescriptor[]>(new ListAllFeaturesSocketMessage());
        if (!Check(all.Error) || all.Data is null) return;

        var enabled = await Daemon.CallAsync<string[]>(new ListContainerFeaturesSocketMessage { ContainerName = _name });
        if (!Check(enabled.Error)) return;

        var enabledSet = new HashSet<string>(enabled.Data ?? Array.Empty<string>());
        ReplaceAll(Features, all.Data.Select(f => new FeatureItem(f, enabledSet.Contains(f.Name))));
    }

    private async Task ApplyFeaturesAsync()
    {
        var toRemove = Features.Where(f => !f.IsSelected && f.IsEnabled).ToArray();
        var toAdd = Features.Where(f => f.IsSelected && !f.IsEnabled).ToArray();
        if (toRemove.Length == 0 && toAdd.Length == 0)
        {
            SetStatus("No feature changes to apply.");
            return;
        }

        var error = await ApplyFeatureChangesAsync(toRemove, toAdd);
        Check(error, "Features applied.");
        await RefreshFeaturesAsync();
        await RefreshOverviewAsync();
    }

    private async Task<string?> ApplyFeatureChangesAsync(FeatureItem[] toRemove, FeatureItem[] toAdd)
    {
        foreach (var feature in toRemove)
        {
            var result = await Daemon.ExecuteAsync(new RemoveFeatureSocketMessage { ContainerName = _name, FeatureName = feature.Name });
            if (result.Error is not null) return result.Error;
        }

        foreach (var feature in toAdd)
        {
            var result = await Daemon.ExecuteAsync(new AddFeatureSocketMessage { ContainerName = _name, FeatureName = feature.Name });
            if (result.Error is not null) return result.Error;
        }

        return null;
    }

    private async Task RefreshProvisionAsync()
    {
        var result = await Daemon.CallAsync<string>(new GetProvisionContentSocketMessage { ContainerName = _name });
        if (!Check(result.Error)) return;

        ProvisionText = result.Data ?? "";
    }

    private async Task EditProvisionAsync()
    {
        var text = await Dialogs.EditText($"Provision script for {_name}", ProvisionText);
        if (text is null) return;

        var result = await Daemon.ExecuteAsync(new SetProvisionContentSocketMessage
        {
            ContainerName = _name,
            Content = text
        });
        Check(result.Error, "Provision script saved.");
        await RefreshProvisionAsync();
    }

    private async Task ApplyProvisionAsync()
    {
        var result = await Daemon.ExecuteAsync(new ProvisionSocketMessage
        {
            ContainerName = _name,
            Uid = Daemon.CallerUid,
            Gid = Daemon.CallerGid
        });
        Check(result.Error, "Provisioning finished.");
    }

    private async Task RefreshSnapshotsAsync()
    {
        var result = await Daemon.CallAsync<Snapshot[]>(new ListSnapshotsSocketMessage(_name));
        if (!Check(result.Error) || result.Data is null) return;

        ReplaceAll(Snapshots, result.Data.Select(s => new SnapshotItem(s)));
    }

    private async Task CreateSnapshotAsync()
    {
        string? created = null;
        var saved = await Dialogs.CreateSnapshot(
            SnapshotNameGenerator.Default(DateTime.UtcNow),
            async name =>
            {
                var result = await Daemon.ExecuteAsync(new CreateSnapshotSocketMessage
                {
                    ContainerName = _name,
                    SnapshotName = name
                });
                if (result.Error is null) created = name;
                return result.Error;
            });
        if (!saved) return;

        SetStatus("Created snapshot " + created + ".");
        await RefreshSnapshotsAsync();
    }

    private async Task RestoreSnapshotAsync(SnapshotItem snapshot)
    {
        var confirmed = await Dialogs.Confirm(
            "Restore snapshot",
            $"Restore {snapshot.Name}? The current state of {_name} will be lost.",
            "Restore",
            danger: true);
        if (!confirmed) return;

        var result = await Daemon.ExecuteAsync(new RestoreSnapshotSocketMessage(_name, snapshot.Name));
        Check(result.Error, $"Restored {snapshot.Name}.");
        await RefreshOverviewAsync();
    }

    private async Task DeleteSnapshotAsync(SnapshotItem snapshot)
    {
        var confirmed = await Dialogs.Confirm(
            "Delete snapshot",
            $"Delete {snapshot.Name}? This cannot be undone.",
            "Delete",
            danger: true);
        if (!confirmed) return;

        var result = await Daemon.ExecuteAsync(new DeleteSnapshotSocketMessage(_name, snapshot.Name));
        Check(result.Error, $"Deleted snapshot {snapshot.Name}.");
        await RefreshSnapshotsAsync();
    }

    private async Task RefreshAttachedAclsAsync()
    {
        var result = await Daemon.CallAsync<NetworkAclSummary[]>(new ListNetworkAclsSocketMessage());
        if (!Check(result.Error) || result.Data is null) return;

        ReplaceAll(AttachedAcls, result.Data
            .Where(a => a.UsedBy.Contains(_name))
            .Select(a => new AclItem(a)));
    }

    private async Task AttachAclAsync()
    {
        var result = await Daemon.CallAsync<NetworkAclSummary[]>(new ListNetworkAclsSocketMessage());
        if (!Check(result.Error) || result.Data is null) return;

        var names = result.Data
            .Where(a => !a.UsedBy.Contains(_name))
            .Select(a => a.Name)
            .ToArray();
        if (names.Length == 0)
        {
            SetStatus("No unattached ACLs available.");
            return;
        }

        var choice = await Dialogs.Choose("Attach ACL", $"Attach an ACL to {_name}.", names, "Attach");
        if (choice is null) return;

        var attach = await Daemon.ExecuteAsync(new AttachNetworkAclsSocketMessage(_name, new[] { choice }));
        Check(attach.Error, $"Attached {choice}.");
        await RefreshAttachedAclsAsync();
    }

    private async Task DetachAclAsync(AclItem acl)
    {
        var result = await Daemon.ExecuteAsync(new DetachNetworkAclsSocketMessage(_name, new[] { acl.Name }));
        Check(result.Error, $"Detached {acl.Name}.");
        await RefreshAttachedAclsAsync();
    }

    private async Task RefreshApplicationsAsync()
    {
        var result = await Daemon.CallAsync<string[]>(new ListExportableApplicationsMessage { ContainerName = _name });
        if (!Check(result.Error) || result.Data is null) return;

        _allApplications = result.Data.ToList();
        FilterApplications();
    }

    private void FilterApplications()
    {
        var selected = SelectedApplication;
        ReplaceAll(Applications, Matching(_allApplications, ApplicationSearch));
        SelectedApplication = selected is not null && Applications.Contains(selected) ? selected : null;
    }

    private async Task ExportApplicationAsync()
    {
        var app = SelectedApplication;
        if (!Require(app, "an application")) return;

        var result = await Daemon.ExecuteAsync(new ExportApplicationSocketMessage
        {
            ContainerName = _name,
            ApplicationPath = app
        });
        Check(result.Error, $"Exported {app}.");
    }

    private async Task RefreshBinariesAsync()
    {
        var result = await Daemon.CallAsync<string[]>(new ListExportableBinariesMessage { ContainerName = _name });
        if (!Check(result.Error) || result.Data is null) return;

        _allBinaries = result.Data.ToList();
        FilterBinaries();
    }

    private void FilterBinaries()
    {
        var selected = SelectedBinary;
        ReplaceAll(Binaries, Matching(_allBinaries, BinarySearch));
        SelectedBinary = selected is not null && Binaries.Contains(selected) ? selected : null;
    }

    private async Task ExportBinaryAsync()
    {
        var binary = SelectedBinary;
        if (!Require(binary, "a binary")) return;

        var result = await Daemon.ExecuteAsync(new ExportBinarySocketMessage
        {
            ContainerName = _name,
            BinaryPath = binary
        });
        Check(result.Error, $"Exported {binary}.");
    }

    private static IEnumerable<string> Matching(IEnumerable<string> items, string query)
    {
        var term = query.Trim();
        return term.Length == 0 ? items : items.Where(i => i.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private async Task RunCommandAsync()
    {
        var executable = LaunchCommand.Trim();
        if (executable.Length == 0)
        {
            ShowError("Enter a command to run.");
            return;
        }

        var args = LaunchArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var result = await Daemon.ExecuteAsync(new LaunchSocketMessage
        {
            ContainerName = _name,
            Uid = Daemon.CallerUid,
            Gid = Daemon.CallerGid,
            Command = executable,
            Args = args,
            WaitForExit = WaitForExit,
            Environment = ProcessEnvironment.GetCurrentEnvironment()
        });
        LaunchOutput = result.Message ?? result.Error ?? "";
        Check(result.Error, "Command finished.");
    }

    private async Task StartAsync()
    {
        var result = await Daemon.StartContainerAsync(_name);
        Check(result.Error, $"Started {_name}.");
        await RefreshOverviewAsync();
    }

    private async Task StopAsync()
    {
        var result = await Daemon.StopContainerAsync(_name);
        Check(result.Error, $"Stopped {_name}.");
        await RefreshOverviewAsync();
    }

    private async Task DeleteAsync()
    {
        var confirmed = await Dialogs.Confirm(
            "Delete container",
            $"Delete {_name}? This cannot be undone.",
            "Delete",
            danger: true);
        if (!confirmed) return;

        var result = await Daemon.DeleteContainerAsync(_name);
        if (!Check(result.Error, $"Deleted {_name}.")) return;

        CloseRequested?.Invoke();
    }
}
