namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Opaque backend-built keys; optional organization metadata is descriptive, not authority.
/// </summary>
public sealed record SettingTargetOptionDto(
    string ProviderKey,
    string DisplayName,
    string? Secondary = null,
    Guid? CompanyId = null,
    Guid? BranchId = null);

/// <summary>
/// Query criteria passed to settings target discovery providers.
/// </summary>
public sealed record SettingManagementTargetQuery(
    string? Search = null,
    string? ParentProviderKey = null,
    SettingManagementOperation Operation = SettingManagementOperation.Read);

/// <summary>
/// Optional integrations supply target discovery without coupling the HTTP layer to their modules.
/// Implementations must authorize the actor and every returned target, including direct non-HTTP calls.
/// </summary>
public interface ISettingManagementTargetProvider
{
    /// <summary>Gets the provider name handled by this target discovery provider.</summary>
    string ProviderName { get; }

    /// <summary>Returns authorized target options matching <paramref name="query"/>.</summary>
    Task<IReadOnlyList<SettingTargetOptionDto>> GetTargetsAsync(
        SettingManagementTargetQuery query,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Application service contract for discovering manageable settings targets.
/// </summary>
public interface ISettingManagementTargetService
{
    /// <summary>Returns authorized target options for the requested provider name.</summary>
    Task<IReadOnlyList<SettingTargetOptionDto>> GetTargetsAsync(
        string providerName,
        SettingManagementTargetQuery query,
        CancellationToken cancellationToken = default);
}
