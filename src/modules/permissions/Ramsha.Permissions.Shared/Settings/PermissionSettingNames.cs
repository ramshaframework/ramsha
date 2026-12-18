namespace Ramsha.Permissions.Shared;

public static class PermissionSettingNames
{
    public const string Group = "PermissionsPolicy";
    public const string RoleCompanyInheritance = "Permissions:Policy:RoleCompanyInheritance";
    public const string UserCompanyInheritance = "Permissions:Policy:UserCompanyInheritance";
    public const string BranchOverrideManagement = "Permissions:Policy:BranchOverrideManagement";
    public const string DirectUserGrantManagement = "Permissions:Policy:DirectUserGrantManagement";
    public static string ProviderManagement(string provider) => $"Permissions:Policy:Providers:{provider}:ManagementEnabled";
    public static IReadOnlyDictionary<string, bool> Defaults(PermissionPolicyOptions options)
    {
        var result = new Dictionary<string, bool>(StringComparer.Ordinal)
        {
            [RoleCompanyInheritance] = options.RoleCompanyInheritance,
            [UserCompanyInheritance] = options.UserCompanyInheritance,
            [BranchOverrideManagement] = options.BranchOverrideManagement,
            [DirectUserGrantManagement] = options.DirectUserGrantManagement
        };
        foreach (var provider in PermissionProviderNames.StandardOrder.Concat(options.EditableProviders).Distinct(StringComparer.Ordinal))
            result.Add(ProviderManagement(provider), options.EditableProviders.Contains(provider));
        return result;
    }
}
