namespace Ramsha.Permissions.Shared;

/// <summary>One immutable snapshot per DI scope/request. Read failures fail closed.</summary>
public interface IPermissionPolicyAccessor
{
    Task<PermissionPolicySnapshot> GetAsync();
}

public sealed record PermissionPolicySnapshot(
    bool RoleCompanyInheritance,
    bool UserCompanyInheritance,
    bool BranchOverrideManagement,
    bool DirectUserGrantManagement,
    IReadOnlyList<string> EditableProviders,
    string Revision)
{
    public static PermissionPolicySnapshot Default { get; } = new(true, true, true, true,
        Array.AsReadOnly(PermissionProviderNames.StandardOrder.ToArray()), "default");

    public bool CanManage(string provider)
        => EditableProviders.Contains(provider, StringComparer.Ordinal) &&
            (BranchOverrideManagement || provider is not (PermissionProviderNames.RoleCompanyBranch or PermissionProviderNames.UserCompanyBranch)) &&
            (DirectUserGrantManagement || provider is not (PermissionProviderNames.User or PermissionProviderNames.UserCompany or PermissionProviderNames.UserCompanyBranch));
}
