using System.Text.Json;

namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Value is a JSON scalar, never a translated label or a JSON-encoded array string.
/// </summary>
public sealed record SettingOptionDto(
    JsonElement Value,
    string DisplayName,
    string? Description,
    int Order,
    bool IsEnabled,
    bool IsStale = false);

/// <summary>
/// SelectionMode: Single/Multi. Source: Static/Dynamic.
/// Dynamic choices load lazily unless ItemsLoaded is true; HasMore indicates incomplete inline data.
/// </summary>
public sealed record SettingOptionsDto(
    string SelectionMode,
    string Source,
    string? SourceKey,
    bool AllowEmpty,
    IReadOnlyList<SettingOptionDto> Items,
    bool ItemsLoaded,
    bool HasMore);

/// <summary>
/// Paged slice of setting options returned from dynamic option queries.
/// </summary>
public sealed record SettingOptionsPageDto(IReadOnlyList<SettingOptionDto> Items, bool HasMore);
