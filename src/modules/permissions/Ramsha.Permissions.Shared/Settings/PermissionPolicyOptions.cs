namespace Ramsha.Permissions.Shared;

/// <summary>Host-owned upper limits. Persisted settings may restrict, never expand these limits.
/// These switches control management, not whether existing provider rows are evaluated.</summary>
public sealed class PermissionPolicyOptions
{
    public HashSet<string> EditableProviders { get; } = new(PermissionProviderNames.StandardOrder, StringComparer.Ordinal);
    public bool RoleCompanyInheritance { get; set; } = true;
    public bool UserCompanyInheritance { get; set; } = true;
    public bool BranchOverrideManagement { get; set; } = true;
    public bool DirectUserGrantManagement { get; set; } = true;
}
