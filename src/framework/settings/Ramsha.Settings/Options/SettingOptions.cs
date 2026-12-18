using System.Globalization;
using System.Text.Json;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

public enum SettingSelectionMode { Single, Multi }
public enum SettingOptionsSource { Static, Dynamic }

/// <summary>A stable scalar value and its presentation. Do not use translated labels as values.</summary>
public record SettingOption(object Value, string? DisplayName = null, string? Description = null,
    int Order = 0, bool IsEnabled = true)
{
    public ILocalizableString? LocalizableDisplayName { get; init; }
    public ILocalizableString? LocalizableDescription { get; init; }
    /// <summary>Lookup-only placeholder for a value no longer returned by the source.</summary>
    public bool IsStale { get; init; }
}

public sealed class SettingOptionsDefinition
{
    public SettingSelectionMode SelectionMode { get; init; }
    public SettingOptionsSource Source => ProviderType is null ? SettingOptionsSource.Static : SettingOptionsSource.Dynamic;
    public IReadOnlyList<SettingOption> Items { get; set; } = [];
    public Type? ProviderType { get; set; }
    public string? SourceKey { get; set; }
    /// <summary>Allows the empty string for a string single choice. Null writes always reset the override.</summary>
    public bool AllowEmpty { get; set; }
    /// <summary>Zero means lazy-only; otherwise load at most this many dynamic choices into management metadata.</summary>
    public int InlineLimit { get; set; }
}

/// <summary>The exact target, not necessarily the current user's active company/branch.
/// Providers may inject current-user/tenant services. They must honor the supplied target.</summary>
public sealed record SettingOptionsContext(SettingDefinition Definition, string ProviderName,
    string? ProviderKey, CultureInfo Culture);

public sealed record SettingOptionsQuery(string? Search = null, int Skip = 0, int Take = 50);
public sealed record SettingOptionsPage(IReadOnlyList<SettingOption> Items, bool HasMore = false);

/// <summary>Register the concrete provider in DI. Implement both paged search and exact batch lookup.
/// Lookup must return matching values (including disabled ones), not just the first page.</summary>
public interface ISettingOptionsProvider
{
    Task<SettingOptionsPage> GetOptionsAsync(SettingOptionsContext context, SettingOptionsQuery query,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SettingOption>> GetByValuesAsync(SettingOptionsContext context,
        IReadOnlyList<JsonElement> values, CancellationToken cancellationToken = default);
}

/// <summary>Trusted server API. Management authorizes the exact target before calling it.</summary>
public interface ISettingOptionsService
{
    Task<SettingOptionsPage> GetAsync(SettingDefinition definition, string providerName, string? providerKey,
        SettingOptionsQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SettingOption>> LookupAsync(SettingDefinition definition, string providerName,
        string? providerKey, IReadOnlyList<JsonElement> values, CancellationToken cancellationToken = default);
    Task ValidateAsync(SettingDefinition definition, object? value, string providerName, string? providerKey,
        CancellationToken cancellationToken = default);
}
