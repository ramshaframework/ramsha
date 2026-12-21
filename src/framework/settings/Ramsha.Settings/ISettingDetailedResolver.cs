namespace Ramsha.Settings;

/// <summary>
/// Trusted runtime API, like <see cref="ISettingResolver"/>. Does not authorize browser access.
/// </summary>
public interface ISettingDetailedResolver
{
    /// <summary>
    /// Resolves a setting along with metadata describing whether it was found and which provider supplied it.
    /// </summary>
    /// <typeparam name="T">The expected value type.</typeparam>
    /// <param name="name">The setting name.</param>
    Task<SettingResolutionDetails<T>> ResolveDetailsAsync<T>(string name);
}

/// <summary>
/// Identifies the value provider and optional scope key that supplied a resolved setting value.
/// </summary>
/// <param name="ProviderName">The provider name.</param>
/// <param name="ProviderKey">The scope key within that provider, or <see langword="null"/> if unknown.</param>
public sealed record SettingValueSource(string ProviderName, string? ProviderKey);

/// <summary>
/// Represents the detailed outcome of resolving a setting.
/// </summary>
/// <typeparam name="T">The resolved value type.</typeparam>
/// <param name="Found">Whether a value was resolved.</param>
/// <param name="Value">The resolved value, when found.</param>
/// <param name="Source">The winning provider metadata, when found.</param>
public sealed record SettingResolutionDetails<T>(bool Found, T? Value, SettingValueSource? Source);

/// <summary>
/// Optional capability for providers with known source keys. Missing support
/// means the key is unknown, not an inferred ambient user/organization identifier.
/// </summary>
public interface ISettingValueSource
{
    /// <summary>
    /// Returns the provider scope key responsible for supplying <paramref name="definition"/>, or <see langword="null"/> if unknown.
    /// </summary>
    /// <param name="definition">The setting definition.</param>
    Task<string?> GetSourceKeyAsync(SettingDefinition definition);
}
