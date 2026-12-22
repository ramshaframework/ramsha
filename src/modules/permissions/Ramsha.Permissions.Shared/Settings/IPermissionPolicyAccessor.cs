namespace Ramsha.Permissions.Shared;

/// <summary>One immutable snapshot per DI scope/request. Read failures fail closed.</summary>
public interface IPermissionPolicyAccessor
{
    /// <summary>Gets the effective permission policy snapshot for the current DI scope.</summary>
    Task<PermissionPolicySnapshot> GetAsync();
}

/// <summary>Immutable effective permission policy flags and revision hash.</summary>
public sealed record PermissionPolicySnapshot(
    bool RoleCompanyInheritance,
    bool UserCompanyInheritance,
    bool BranchOverrideManagement,
    bool DirectUserGrantManagement,
    IReadOnlyList<string> EditableProviders,
    string Revision)
{
    /// <summary>Default permissive policy snapshot used when no accessor is registered.</summary>
    public static PermissionPolicySnapshot Default { get; } = new(
        true,
        true,
        true,
        true,
        Array.AsReadOnly(PermissionProviderNames.StandardOrder.ToArray()),
        "default");

    /// <summary>Checks whether management mutations are enabled for <paramref name="provider"/>.</summary>
    public bool CanManage(string provider)
        => EditableProviders.Contains(provider, StringComparer.Ordinal) &&
            (BranchOverrideManagement || provider is not (PermissionProviderNames.RoleCompanyBranch or PermissionProviderNames.UserCompanyBranch)) &&
            (DirectUserGrantManagement || provider is not (PermissionProviderNames.User or PermissionProviderNames.UserCompany or PermissionProviderNames.UserCompanyBranch));
}
