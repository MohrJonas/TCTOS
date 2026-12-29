using TCTOS.Abstractions.Data;

namespace TCTOS.GUI.ViewModels;

public sealed record CreateContainerRequest(
    string Name, 
    string Image, 
    string? Description, 
    IReadOnlyList<string> Features, 
    Color Color,
    bool Privileged,
    string DiskSize    
);

public sealed record AddAclRuleRequest(string RuleAction, string Destination, string? Protocol, string? Port, int? Index);
