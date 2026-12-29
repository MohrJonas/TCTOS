using System.Collections.ObjectModel;
using System.Windows.Input;
using TCTOS.Abstractions.Data;
using TCTOS.Abstractions.Data.Messages;
using TCTOS.GUI.Services;
using TCTOS.Operations;

namespace TCTOS.GUI.ViewModels;

public sealed class MainViewModel : DaemonViewModel
{
    private int _selectedTabIndex;
    private ContainerItem? _selectedContainer;
    private AclItem? _selectedAcl;
    private string _aclTitle = "Select an ACL";
    private string _aclDescription = "";
    private string _aclUsedBy = "";
    private string _containerSearch = "";

    public MainViewModel(DaemonClient daemon, IDialogs dialogs) : base(daemon, dialogs)
    {
        RefreshCommand = Command(RefreshAllAsync);
        CreateContainerCommand = Command(CreateContainerAsync);
        DoctorCommand = Command(RunDoctorAsync);
        DeleteContainerCommand = ItemCommand<ContainerItem>(DeleteContainerAsync);
        StartContainerCommand = ItemCommand<ContainerItem>(StartContainerAsync);
        StopContainerCommand = ItemCommand<ContainerItem>(StopContainerAsync);
        OpenContainerCommand = Command(OpenContainer);
        CreateAclCommand = Command(CreateAclAsync);
        DeleteAclCommand = ItemCommand<AclItem>(DeleteAclAsync);
        AddRuleCommand = Command(AddRuleAsync);
        RemoveRuleCommand = ItemCommand<AclRuleItem>(RemoveRuleAsync);
        SelectContainersCommand = new RelayCommand(() => SelectTab(0));
        SelectAclsCommand = new RelayCommand(() => SelectTab(1));
        SelectFeaturesCommand = new RelayCommand(() => SelectTab(2));
    }

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set
        {
            if (!SetProperty(ref _selectedTabIndex, value)) return;

            OnPropertyChanged(nameof(IsContainersTab));
            OnPropertyChanged(nameof(IsAclsTab));
            OnPropertyChanged(nameof(IsFeaturesTab));
            OnPropertyChanged(nameof(PageTitle));
            OnPropertyChanged(nameof(PrimaryActionLabel));
            OnPropertyChanged(nameof(PrimaryActionCommand));
            OnPropertyChanged(nameof(HasPrimaryAction));
            _ = RunSafely(RefreshCurrentAsync);
        }
    }

    public bool IsContainersTab => _selectedTabIndex == 0;

    public bool IsAclsTab => _selectedTabIndex == 1;

    public bool IsFeaturesTab => _selectedTabIndex == 2;

    public string PageTitle => _selectedTabIndex switch
    {
        1 => "Network ACLs",
        2 => "Features",
        _ => "Containers"
    };

    public bool HasPrimaryAction => _selectedTabIndex != 2;

    public string PrimaryActionLabel => _selectedTabIndex == 1 ? "New ACL" : "New container";

    public ICommand? PrimaryActionCommand => _selectedTabIndex == 1 ? CreateAclCommand : CreateContainerCommand;

    public string ContainerSearch
    {
        get => _containerSearch;
        set
        {
            if (SetProperty(ref _containerSearch, value)) RebuildFilteredContainers();
        }
    }

    public ObservableCollection<ContainerItem> Containers { get; } = new();

    public ObservableCollection<ContainerItem> FilteredContainers { get; } = new();

    public ContainerItem? SelectedContainer
    {
        get => _selectedContainer;
        set => SetProperty(ref _selectedContainer, value);
    }

    public ObservableCollection<AclItem> Acls { get; } = new();

    public AclItem? SelectedAcl
    {
        get => _selectedAcl;
        set
        {
            if (!SetProperty(ref _selectedAcl, value)) return;

            if (value is null)
            {
                ClearAclDetails();
                return;
            }

            var name = value.Name;
            _ = RunSafely(() => ShowAclAsync(name));
        }
    }

    public string AclTitle
    {
        get => _aclTitle;
        private set => SetProperty(ref _aclTitle, value);
    }

    public string AclDescription
    {
        get => _aclDescription;
        private set => SetProperty(ref _aclDescription, value);
    }

    public string AclUsedBy
    {
        get => _aclUsedBy;
        private set => SetProperty(ref _aclUsedBy, value);
    }

    public ObservableCollection<AclRuleItem> Rules { get; } = new();

    public ObservableCollection<FeatureItem> Features { get; } = new();

    public RelayCommand RefreshCommand { get; }
    public RelayCommand CreateContainerCommand { get; }
    public RelayCommand DoctorCommand { get; }
    public RelayCommand<ContainerItem> DeleteContainerCommand { get; }
    public RelayCommand<ContainerItem> StartContainerCommand { get; }
    public RelayCommand<ContainerItem> StopContainerCommand { get; }
    public RelayCommand OpenContainerCommand { get; }
    public RelayCommand CreateAclCommand { get; }
    public RelayCommand<AclItem> DeleteAclCommand { get; }
    public RelayCommand AddRuleCommand { get; }
    public RelayCommand<AclRuleItem> RemoveRuleCommand { get; }
    public RelayCommand SelectContainersCommand { get; }
    public RelayCommand SelectAclsCommand { get; }
    public RelayCommand SelectFeaturesCommand { get; }

    public Task RefreshAsync() => RunSafely(RefreshAllAsync);

    private void SelectTab(int index) => SelectedTabIndex = index;

    private Task RefreshAllAsync() =>
        Task.WhenAll(RefreshContainersAsync(), RefreshAclsAsync(), RefreshFeaturesAsync());

    private Task RefreshCurrentAsync() => SelectedTabIndex switch
    {
        0 => RefreshContainersAsync(),
        1 => RefreshAclsAsync(),
        2 => RefreshFeaturesAsync(),
        _ => Task.CompletedTask
    };

    private async Task RefreshContainersAsync()
    {
        var result = await Daemon.CallAsync<Container[]>(new ListContainersSocketMessage());
        if (!Check(result.Error) || result.Data is null) return;

        ReplaceAll(Containers, result.Data.Select(c => new ContainerItem(c)));
        RebuildFilteredContainers();
    }

    private void RebuildFilteredContainers()
    {
        var selectedName = SelectedContainer?.Name;
        var query = ContainerSearch.Trim();
        ReplaceAll(FilteredContainers, Containers.Where(c =>
            query.Length == 0 || c.Name.Contains(query, StringComparison.OrdinalIgnoreCase)));
        SelectedContainer = FilteredContainers.FirstOrDefault(c => c.Name == selectedName);
    }

    private async Task RefreshAclsAsync()
    {
        var selectedName = SelectedAcl?.Name;
        var result = await Daemon.CallAsync<NetworkAclSummary[]>(new ListNetworkAclsSocketMessage());
        if (!Check(result.Error) || result.Data is null) return;

        ReplaceAll(Acls, result.Data.Select(a => new AclItem(a)));
        SelectedAcl = Acls.FirstOrDefault(a => a.Name == selectedName);
    }

    private async Task RefreshFeaturesAsync()
    {
        var result = await Daemon.CallAsync<FeatureDescriptor[]>(new ListAllFeaturesSocketMessage());
        if (!Check(result.Error) || result.Data is null) return;

        ReplaceAll(Features, result.Data.Select(f => new FeatureItem(f)));
    }

    private async Task ShowAclAsync(string name)
    {
        var result = await Daemon.CallAsync<NetworkAclDetails>(new ShowNetworkAclSocketMessage(name));
        if (SelectedAcl?.Name != name) return;
        if (!Check(result.Error) || result.Data is not { } details) return;

        AclTitle = details.Name;
        AclDescription = string.IsNullOrWhiteSpace(details.Description) ? "No description." : details.Description;
        AclUsedBy = Format.UsedBy(details.UsedBy);
        ReplaceAll(Rules, details.Rules.Select(r => new AclRuleItem(r)));
    }

    private void ClearAclDetails()
    {
        AclTitle = "Select an ACL";
        AclDescription = "";
        AclUsedBy = "";
        Rules.Clear();
    }

    private async Task CreateContainerAsync()
    {
        var created = await Dialogs.CreateContainer(SubmitCreateContainerAsync);
        if (created) await RefreshContainersAsync();
    }

    private async Task RunDoctorAsync()
    {
        var finished = await Dialogs.Doctor(async () =>
        {
            var result = await Daemon.ExecuteAsync(new DoctorSocketMessage());
            return result.Error;
        });
        if (finished) SetStatus("Doctor finished.");
        await RefreshContainersAsync();
    }

    private async Task<string?> SubmitCreateContainerAsync(CreateContainerRequest request)
    {
        var result = await Daemon.ExecuteAsync(new CreateContainerSocketMessage
        {
            ContainerName = request.Name,
            Image = request.Image,
            Description = request.Description,
            Features = request.Features.ToArray(),
            Color = request.Color,
            Uid = Daemon.CallerUid,
            Gid = Daemon.CallerGid,
            Privileged = request.Privileged,
            DiskSize = request.DiskSize
        });
        if (result.Error is not null) return result.Error;

        SetStatus($"Created {request.Name}.");
        return null;
    }

    private async Task DeleteContainerAsync(ContainerItem container)
    {
        var confirmed = await Dialogs.Confirm(
            "Delete container",
            $"Delete {container.Name}? This cannot be undone.",
            "Delete",
            danger: true);
        if (!confirmed) return;

        var result = await Daemon.DeleteContainerAsync(container.Name);
        Check(result.Error, $"Deleted {container.Name}.");
        await RefreshContainersAsync();
    }

    private async Task StartContainerAsync(ContainerItem container)
    {
        var result = await Daemon.StartContainerAsync(container.Name);
        Check(result.Error, $"Started {container.Name}.");
        await RefreshContainersAsync();
    }

    private async Task StopContainerAsync(ContainerItem container)
    {
        var result = await Daemon.StopContainerAsync(container.Name);
        Check(result.Error, $"Stopped {container.Name}.");
        await RefreshContainersAsync();
    }

    private Task OpenContainer()
    {
        var container = SelectedContainer;
        if (!Require(container, "a container")) return Task.CompletedTask;

        Dialogs.OpenContainer(container.Name, () => _ = RunSafely(RefreshAllAsync));
        return Task.CompletedTask;
    }

    private async Task CreateAclAsync()
    {
        var values = await Dialogs.Form(
            "New ACL",
            "Create a network ACL.",
            new[]
            {
                new FormFieldItem("Name", hint: "e.g. web-only", required: true),
                new FormFieldItem("Description", hint: "Optional")
            },
            "Create");
        if (values is null) return;

        var name = values[0];
        if (!NameValidator.IsValidNetworkAclName(name))
        {
            ShowError("ACL name is invalid.");
            return;
        }

        var description = values[1].Length == 0 ? null : values[1];
        var result = await Daemon.ExecuteAsync(new CreateNetworkAclSocketMessage(name, description));
        Check(result.Error, $"Created ACL {name}.");
        await RefreshAclsAsync();
    }

    private async Task DeleteAclAsync(AclItem acl)
    {
        var confirmed = await Dialogs.Confirm(
            "Delete ACL",
            $"Delete {acl.Name}? This cannot be undone.",
            "Delete",
            danger: true);
        if (!confirmed) return;

        var result = await Daemon.ExecuteAsync(new DeleteNetworkAclSocketMessage(acl.Name));
        Check(result.Error, $"Deleted ACL {acl.Name}.");
        await RefreshAclsAsync();
    }

    private async Task AddRuleAsync()
    {
        var acl = SelectedAcl;
        if (!Require(acl, "an ACL")) return;

        var rule = await Dialogs.AddAclRule();
        if (rule is null) return;

        var result = await Daemon.ExecuteAsync(new AddNetworkAclRuleSocketMessage(
            acl.Name,
            rule.RuleAction,
            rule.Destination,
            rule.Protocol,
            rule.Port,
            rule.Index));
        Check(result.Error, "Rule added.");
        await RefreshAclsAsync();
    }

    private async Task RemoveRuleAsync(AclRuleItem rule)
    {
        var acl = SelectedAcl;
        if (!Require(acl, "an ACL")) return;

        if (NetworkAclRuleValidator.ValidateRemoveRuleIndex(rule.Index) is { } error)
        {
            ShowError(error);
            return;
        }

        var result = await Daemon.ExecuteAsync(new RemoveNetworkAclRuleSocketMessage(acl.Name, rule.Index));
        Check(result.Error, "Rule removed.");
        await RefreshAclsAsync();
    }
}
