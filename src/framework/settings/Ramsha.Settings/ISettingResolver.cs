namespace Ramsha.Settings;

/// <summary>
/// Resolves effective runtime setting values across the configured provider chain.
/// </summary>
public interface ISettingResolver
{
    /// <summary>
    /// Resolves the effective value of the setting identified by <paramref name="name"/>.
    /// </summary>
    /// <typeparam name="T">The expected value type.</typeparam>
    /// <param name="name">The setting name.</param>
    Task<T?> ResolveAsync<T>(string name);

    /// <summary>
    /// Resolves multiple settings in a single call. The default implementation falls back to sequential reads;
    /// the built-in <see cref="SettingResolver"/> batches capable value providers.
    /// </summary>
    /// <param name="names">The setting names to resolve.</param>
    /// <returns>A dictionary mapping each requested distinct setting name to its resolved value (or <see langword="null"/>).</returns>
    async Task<IReadOnlyDictionary<string, object?>> ResolveManyAsync(IEnumerable<string> names)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var name in names.Distinct(StringComparer.Ordinal))
        {
            values.Add(name, await ResolveAsync<object>(name));
        }

        return values;
    }
}
