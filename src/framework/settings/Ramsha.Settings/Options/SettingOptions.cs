using System.Globalization;
using System.Text.Json;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

/// <summary>
/// Specifies whether an option setting accepts a single value or multiple values.
/// </summary>
public enum SettingSelectionMode
{
    /// <summary>Accepts a single scalar option value.</summary>
    Single,

    /// <summary>Accepts a collection of distinct option values.</summary>
    Multi
}

/// <summary>
/// Specifies whether setting options are statically defined or loaded dynamically from a DI provider.
/// </summary>
public enum SettingOptionsSource
{
    /// <summary>Options are declared statically on the setting definition.</summary>
    Static,

    /// <summary>Options are loaded at runtime from an <see cref="ISettingOptionsProvider"/>.</summary>
    Dynamic
}

/// <summary>
/// A stable scalar value and its presentation. Do not use translated labels as values.
/// </summary>
/// <param name="Value">The stable underlying option value.</param>
/// <param name="DisplayName">An optional non-localized display label.</param>
/// <param name="Description">An optional non-localized description.</param>
/// <param name="Order">Sort order used when presenting options.</param>
/// <param name="IsEnabled">Whether the option may be selected for new values.</param>
public record SettingOption(
    object Value,
    string? DisplayName = null,
    string? Description = null,
    int Order = 0,
    bool IsEnabled = true)
{
    /// <summary>
    /// Gets an optional deferred localizable display name.
    /// </summary>
    public ILocalizableString? LocalizableDisplayName { get; init; }

    /// <summary>
    /// Gets an optional deferred localizable description.
    /// </summary>
    public ILocalizableString? LocalizableDescription { get; init; }

    /// <summary>
    /// Lookup-only placeholder for a value no longer returned by the source.
    /// </summary>
    public bool IsStale { get; init; }
}

/// <summary>
/// Metadata describing static or dynamic selectable options for a <see cref="SettingDefinition"/>.
/// </summary>
public sealed class SettingOptionsDefinition
{
    /// <summary>
    /// Gets whether the setting accepts a single or multiple values.
    /// </summary>
    public SettingSelectionMode SelectionMode { get; init; }

    /// <summary>
    /// Gets whether options are static or provided dynamically.
    /// </summary>
    public SettingOptionsSource Source => ProviderType is null ? SettingOptionsSource.Static : SettingOptionsSource.Dynamic;

    /// <summary>
    /// Gets or sets the static option entries when <see cref="Source"/> is <see cref="SettingOptionsSource.Static"/>.
    /// </summary>
    public IReadOnlyList<SettingOption> Items { get; set; } = [];

    /// <summary>
    /// Gets or sets the DI type implementing <see cref="ISettingOptionsProvider"/> for dynamic options.
    /// </summary>
    public Type? ProviderType { get; set; }

    /// <summary>
    /// Gets or sets the logical source key identifying the dynamic provider.
    /// </summary>
    public string? SourceKey { get; set; }

    /// <summary>
    /// Allows the empty string for a string single choice. <see langword="null"/> writes always reset the override.
    /// </summary>
    public bool AllowEmpty { get; set; }

    /// <summary>
    /// Zero means lazy-only; otherwise load at most this many dynamic choices into management metadata.
    /// </summary>
    public int InlineLimit { get; set; }
}

/// <summary>
/// The exact target, not necessarily the current user's active company/branch.
/// Providers may inject current-user/tenant services. They must honor the supplied target.
/// </summary>
/// <param name="Definition">The target setting definition.</param>
/// <param name="ProviderName">The target scope provider name.</param>
/// <param name="ProviderKey">The target scope provider key.</param>
/// <param name="Culture">The UI culture for localizing returned option labels.</param>
public sealed record SettingOptionsContext(
    SettingDefinition Definition,
    string ProviderName,
    string? ProviderKey,
    CultureInfo Culture);

/// <summary>
/// Paging and search parameters for querying selectable setting options.
/// </summary>
/// <param name="Search">Optional case-insensitive filter query.</param>
/// <param name="Skip">Number of items to skip.</param>
/// <param name="Take">Maximum number of items to return.</param>
public sealed record SettingOptionsQuery(string? Search = null, int Skip = 0, int Take = 50);

/// <summary>
/// A single page of setting options.
/// </summary>
/// <param name="Items">The returned options for this page.</param>
/// <param name="HasMore">Whether additional options exist beyond this page.</param>
public sealed record SettingOptionsPage(IReadOnlyList<SettingOption> Items, bool HasMore = false);

/// <summary>
/// Register the concrete provider in DI. Implement both paged search and exact batch lookup.
/// Lookup must return matching values (including disabled ones), not just the first page.
/// </summary>
public interface ISettingOptionsProvider
{
    /// <summary>
    /// Returns a filtered page of selectable options for the specified target context.
    /// </summary>
    /// <param name="context">The target setting and scope context.</param>
    /// <param name="query">Paging and search criteria.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task<SettingOptionsPage> GetOptionsAsync(
        SettingOptionsContext context,
        SettingOptionsQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks up exact option metadata for the specified canonical values, including disabled entries.
    /// </summary>
    /// <param name="context">The target setting and scope context.</param>
    /// <param name="values">The canonical JSON values to resolve.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task<IReadOnlyList<SettingOption>> GetByValuesAsync(
        SettingOptionsContext context,
        IReadOnlyList<JsonElement> values,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Trusted server API. Management authorizes the exact target before calling it.
/// </summary>
public interface ISettingOptionsService
{
    /// <summary>
    /// Returns a normalized page of options for <paramref name="definition"/> at the specified scope.
    /// </summary>
    Task<SettingOptionsPage> GetAsync(
        SettingDefinition definition,
        string providerName,
        string? providerKey,
        SettingOptionsQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves metadata for exact option values, returning stale placeholders for unknown values.
    /// </summary>
    Task<IReadOnlyList<SettingOption>> LookupAsync(
        SettingDefinition definition,
        string providerName,
        string? providerKey,
        IReadOnlyList<JsonElement> values,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates that <paramref name="value"/> contains only allowed enabled options for the target scope.
    /// </summary>
    Task ValidateAsync(
        SettingDefinition definition,
        object? value,
        string providerName,
        string? providerKey,
        CancellationToken cancellationToken = default);
}
