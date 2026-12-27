using TCTOS.Abstractions.Data;

namespace TCTOS.GUI.ViewModels;

public sealed class ContainerItem
{
    public ContainerItem(Container container)
    {
        Name = container.ContainerName;
        DisplayName = Format.ShortName(Name);
        Description = Format.OrDash(container.Description);
        Status = container.Status;
        FeatureChips = container.EnabledFeatures.Select(f => new FeatureChipItem(f)).ToArray();
        Color = ColorItem.FromRgb(container.Color.Red, container.Color.Green, container.Color.Blue);
    }

    public string Name { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public string Status { get; }
    public IReadOnlyList<FeatureChipItem> FeatureChips { get; }
    public ColorItem Color { get; }
    public bool IsRunning => Status == "Running";
}

public sealed class AclItem
{
    public AclItem(NetworkAclSummary acl)
    {
        Name = acl.Name;
        RuleCount = acl.RuleCount;
        UsedBy = Format.UsedBy(acl.UsedBy);
    }

    public string Name { get; }
    public int RuleCount { get; }
    public string UsedBy { get; }
}

public sealed class AclRuleItem
{
    public AclRuleItem(NetworkAclRuleEntry rule)
    {
        Index = rule.Index;
        Action = rule.Action;
        Destination = rule.Destination;
        Protocol = Format.OrDash(rule.Protocol);
        Port = Format.OrDash(rule.Port);
    }

    public int Index { get; }
    public string Action { get; }
    public string Destination { get; }
    public string Protocol { get; }
    public string Port { get; }
}

public sealed class FeatureItem : ViewModelBase
{
    private bool _isSelected;

    public FeatureItem(FeatureDescriptor feature, bool enabled = false)
    {
        Name = feature.Name;
        Description = feature.Description;
        Depends = Format.OrDash(Format.Join(feature.DependsOn));
        Conflicts = Format.OrDash(Format.Join(feature.ConflictsWith));
        IsEnabled = enabled;
        _isSelected = enabled;
    }

    public string Name { get; }
    public string Description { get; }
    public string Depends { get; }
    public string Conflicts { get; }
    public bool IsEnabled { get; }
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }
    public string State => IsEnabled ? "Enabled" : "Disabled";
}

public sealed class SnapshotItem
{
    public SnapshotItem(Snapshot snapshot)
    {
        Name = snapshot.SnapshotName;
        Created = Format.FormatTime(snapshot.CreatedAt);
        Stateful = snapshot.Stateful ? "Yes" : "No";
        Size = Format.FormatSize(snapshot.Size);
        Expires = Format.FormatTime(snapshot.ExpiresAt);
    }

    public string Name { get; }
    public string Created { get; }
    public string Stateful { get; }
    public string Size { get; }
    public string Expires { get; }
}

public sealed class FormFieldItem : ViewModelBase
{
    private string _value;

    public FormFieldItem(string label, string value = "", string hint = "", bool required = false)
    {
        Label = label;
        _value = value;
        Hint = hint;
        Required = required;
    }

    public string Label { get; }
    public string Value { get => _value; set => SetProperty(ref _value, value); }
    public string Hint { get; }
    public bool Required { get; }
}
