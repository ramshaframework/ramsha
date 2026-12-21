namespace Ramsha.Settings;

/// <summary>
/// Contributes setting values for a single provider scope (for example, Configuration, Memory, User, or Global).
/// </summary>
public interface ISettingValueResolver
{
    /// <summary>
    /// Resolves a setting while distinguishing missing values from <see langword="default"/>(<typeparamref name="T"/>).
    /// Override this method when a value-type provider must distinguish missing from default.
    /// </summary>
    /// <typeparam name="T">The expected value type.</typeparam>
    /// <param name="def">The setting definition to resolve.</param>
    async Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def)
    {
        var value = await ResolveAsync<T>(def);
        return new(value is not null, value);
    }

    /// <summary>
    /// Gets the unique provider name identifying this resolver.
    /// </summary>
    string GetProviderName();

    /// <summary>
    /// Resolves the setting value for <paramref name="def"/>, or returns <see langword="default"/> if absent.
    /// </summary>
    /// <typeparam name="T">The expected value type.</typeparam>
    /// <param name="def">The setting definition to resolve.</param>
    Task<T?> ResolveAsync<T>(SettingDefinition def);
}
