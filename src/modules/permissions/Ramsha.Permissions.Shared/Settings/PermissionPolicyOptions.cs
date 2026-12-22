namespace Ramsha.Permissions.Shared;

/// <summary>Host-owned upper limits. Persisted settings may restrict, never expand these limits.
/// These switches control management, not whether existing provider rows are evaluated.</summary>
public sealed class PermissionPolicyOptions
{
    /// <summary>Gets the set of provider codes allowed to be edited.</summary>
    public HashSet<string> EditableProviders { get; } = new(PermissionProviderNames.StandardOrder, StringComparer.Ordinal);

    /// <summary>Gets or sets whether company-level role grants may inherit into branch evaluations.</summary>
    public bool RoleCompanyInheritance { get; set; } = true;

    /// <summary>Gets or sets whether company-level user grants may inherit into branch evaluations.</summary>
    public bool UserCompanyInheritance { get; set; } = true;

    /// <summary>Gets or sets whether branch-level overrides may be managed.</summary>
    public bool BranchOverrideManagement { get; set; } = true;

    /// <summary>Gets or sets whether direct user grants (<c>U</c>, <c>UC</c>, <c>UCB</c>) may be managed.</summary>
    public bool DirectUserGrantManagement { get; set; } = true;
}
