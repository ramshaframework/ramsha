namespace Ramsha.SettingsManagement.Contracts;

/// <summary>Explicit inheritance context for U. Use G with an empty key to request
/// no organization, or an installed context provider (e.g. Company/Branch).
/// Never inferred from an administrator's active organization.</summary>
public sealed record SettingEffectiveContext(string ProviderName, string? ProviderKey);

public sealed record SettingEffectiveScope(string ProviderName, string ProviderKey);
public sealed record SettingEffectiveSourceDto(string ProviderName, string? ProviderKey);

/// <summary>Found is null when redacted. A null Source means absent or undisclosed;
/// a null source key means unknown/not applicable, never an inferred key.
/// Values replace the entire setting object; JSON fields are not merged.</summary>
public sealed record SettingEffectiveValueDto(string Name, string ProviderName, string ProviderKey,
    bool? Found, object? EffectiveValue, SettingEffectiveSourceDto? Source,
    bool HasOverride, object? OverrideValue, bool IsSecret, bool CanEdit, bool CanReset);

/// <summary>Optional integration defining the complete ordered persisted scope chain
/// (including the requested target, excluding C/M). Implementations must validate
/// explicit context access/activity, never infer it from ambient organization.
/// Target item authorization is performed separately by SettingsService.</summary>
public interface ISettingEffectiveScopeProvider
{
    bool Supports(string providerName);
    Task<IReadOnlyList<SettingEffectiveScope>> GetScopesAsync(string providerName, string providerKey,
        SettingEffectiveContext? context, CancellationToken cancellationToken = default);
}
