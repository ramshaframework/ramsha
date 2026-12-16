namespace Ramsha.SettingsManagement.Contracts;

/// <summary>Opaque backend-built keys; optional organization metadata is descriptive, not authority.</summary>
public sealed record SettingTargetOptionDto(string ProviderKey, string DisplayName, string? Secondary = null,
    Guid? CompanyId = null, Guid? BranchId = null);

public sealed record SettingManagementTargetQuery(string? Search = null, string? ParentProviderKey = null,
    SettingManagementOperation Operation = SettingManagementOperation.Read);

/// <summary>Optional integrations supply target discovery without coupling the HTTP layer to their modules.
/// Implementations must authorize the actor and every returned target, including direct non-HTTP calls.</summary>
public interface ISettingManagementTargetProvider
{
    string ProviderName { get; }
    Task<IReadOnlyList<SettingTargetOptionDto>> GetTargetsAsync(SettingManagementTargetQuery query,
        CancellationToken cancellationToken = default);
}

public interface ISettingManagementTargetService
{
    Task<IReadOnlyList<SettingTargetOptionDto>> GetTargetsAsync(string providerName, SettingManagementTargetQuery query,
        CancellationToken cancellationToken = default);
}
