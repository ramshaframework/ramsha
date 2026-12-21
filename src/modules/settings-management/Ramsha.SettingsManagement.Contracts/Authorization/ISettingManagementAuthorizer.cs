namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Operations evaluated by <see cref="ISettingManagementAuthorizer"/>.
/// </summary>
public enum SettingManagementOperation
{
    /// <summary>Discover whether a management provider is visible to the caller.</summary>
    DiscoverProvider,

    /// <summary>Read setting definitions, options, or values.</summary>
    Read,

    /// <summary>Write or update a setting override.</summary>
    Write,

    /// <summary>Reset (delete) a setting override.</summary>
    Reset
}

/// <summary>
/// ProviderKey is normalized except during provider discovery (no target selected yet).
/// A null SettingName is a scope/catalog check; item checks follow before metadata/value access.
/// </summary>
public sealed record SettingManagementResource(
    SettingManagementOperation Operation,
    string ProviderName,
    string? ProviderKey,
    string? SettingName = null,
    string? GroupName = null,
    bool IsSecret = false,
    bool IsUserEditable = false)
{
    /// <summary>
    /// Non-null only during an additional source-disclosure check on an
    /// already-authorized effective target read. A 403 hides Source, not the value.
    /// Default policy permits provenance with target read; hosts may narrow it.
    /// </summary>
    public SettingEffectiveSourceDto? EffectiveSource { get; init; }

    /// <summary>The explicit U inheritance context, if any, for effective reads.</summary>
    public SettingEffectiveContext? EffectiveContext { get; init; }
}

/// <summary>
/// Privileged access can manage non-user-editable definitions and write/reset secrets.
/// It never permits reading secret values. Hosts must authorize target ownership themselves.
/// </summary>
public sealed record SettingManagementAccess(bool IsPrivileged);

/// <summary>
/// Authorization hook evaluated on every settings management operation.
/// </summary>
public interface ISettingManagementAuthorizer
{
    /// <summary>
    /// Throw 401/403 when denied. Collection reads/discovery omit items denied with 403.
    /// This grants no runtime scope access; the host must validate its organization context separately.
    /// </summary>
    Task<SettingManagementAccess> AuthorizeAsync(SettingManagementResource resource);
}
