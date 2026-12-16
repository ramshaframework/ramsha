namespace Ramsha.Settings;

/// <summary>Trusted runtime API, like ISettingResolver. Does not authorize browser access.</summary>
public interface ISettingDetailedResolver
{
    Task<SettingResolutionDetails<T>> ResolveDetailsAsync<T>(string name);
}

public sealed record SettingValueSource(string ProviderName, string? ProviderKey);
public sealed record SettingResolutionDetails<T>(bool Found, T? Value, SettingValueSource? Source);

/// <summary>Optional capability for providers with known source keys. Missing support
/// means the key is unknown, not an inferred ambient user/organization identifier.</summary>
public interface ISettingValueSource
{
    Task<string?> GetSourceKeyAsync(SettingDefinition definition);
}
