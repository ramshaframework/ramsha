namespace Ramsha.SettingsManagement.Contracts;

public enum SettingManagementOperation { DiscoverProvider, Read, Write, Reset }

/// <summary>ProviderKey is normalized except during provider discovery (no target selected yet).
/// A null SettingName is a scope/catalog check; item checks follow before metadata/value access.</summary>
public sealed record SettingManagementResource(SettingManagementOperation Operation,
    string ProviderName, string? ProviderKey, string? SettingName = null, string? GroupName = null,
    bool IsSecret = false, bool IsUserEditable = false);

/// <summary>Privileged access can manage non-user-editable definitions and write/reset secrets.
/// It never permits reading secret values. Hosts must authorize target ownership themselves.</summary>
public sealed record SettingManagementAccess(bool IsPrivileged);

public interface ISettingManagementAuthorizer
{
    /// <summary>Throw 401/403 when denied. Collection reads/discovery omit items denied with 403.
    /// This grants no runtime scope access; the host must validate its organization context separately.</summary>
    Task<SettingManagementAccess> AuthorizeAsync(SettingManagementResource resource);
}
