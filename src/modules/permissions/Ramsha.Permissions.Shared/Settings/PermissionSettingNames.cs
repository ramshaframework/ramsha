namespace Ramsha.Permissions.Shared;

/// <summary>
/// Setting names and default-resolution helpers for the permission policy engine.
/// </summary>
public static class PermissionSettingNames
{
    /// <summary>Settings group name for permission policies.</summary>
    public const string Group = "PermissionsPolicy";

    /// <summary>Controls inheritance of <c>RC</c> grants into branch scopes.</summary>
    public const string RoleCompanyInheritance = "Permissions:Policy:RoleCompanyInheritance";

    /// <summary>Controls inheritance of <c>UC</c> grants into branch scopes.</summary>
    public const string UserCompanyInheritance = "Permissions:Policy:UserCompanyInheritance";

    /// <summary>Controls whether branch override providers (<c>RCB</c>/<c>UCB</c>) are editable.</summary>
    public const string BranchOverrideManagement = "Permissions:Policy:BranchOverrideManagement";

    /// <summary>Controls whether direct user providers (<c>U</c>/<c>UC</c>/<c>UCB</c>) are editable.</summary>
    public const string DirectUserGrantManagement = "Permissions:Policy:DirectUserGrantManagement";

    /// <summary>Builds the setting name controlling management enablement for <paramref name="provider"/>.</summary>
    public static string ProviderManagement(string provider) => $"Permissions:Policy:Providers:{provider}:ManagementEnabled";

    /// <summary>Builds the dictionary of policy setting names and host-configured upper limits.</summary>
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
        {
            result.Add(ProviderManagement(provider), options.EditableProviders.Contains(provider));
        }

        return result;
    }
}
