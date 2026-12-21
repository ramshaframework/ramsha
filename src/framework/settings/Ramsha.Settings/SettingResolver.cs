namespace Ramsha.Settings;

/// <summary>
/// Default <see cref="ISettingResolver"/> and <see cref="ISettingDetailedResolver"/> implementation
/// querying value resolvers in order with optional batching support.
/// </summary>
/// <param name="definitionStore">The setting definition catalog.</param>
/// <param name="settingValueResolver">Manager supplying the ordered value resolver chain.</param>
public class SettingResolver(
    ISettingDefinitionStore definitionStore,
    ISettingValueResolverManager settingValueResolver) : ISettingResolver, ISettingDetailedResolver
{
    /// <inheritdoc />
    public async Task<SettingResolutionDetails<T>> ResolveDetailsAsync<T>(string name)
    {
        var definition = await definitionStore.FindAsync(name);
        if (definition is null)
        {
            return new(false, default, null);
        }

        SettingValues.CheckType<T>(definition);
        foreach (var resolver in settingValueResolver.Resolvers)
        {
            if (definition.Providers.Count > 0 && !definition.Providers.Contains(resolver.GetProviderName()))
            {
                continue;
            }

            var result = await resolver.TryResolveAsync<T>(definition);
            if (!result.Found)
            {
                continue;
            }

            var key = resolver is ISettingValueSource source ? await source.GetSourceKeyAsync(definition) : null;
            return new(true, result.Value, new(resolver.GetProviderName(), key));
        }

        return new(false, default, null);
    }

    /// <inheritdoc />
    public async Task<T?> ResolveAsync<T>(string name)
    {
        var setting = await definitionStore.FindAsync(name);
        if (setting is null)
        {
            return default;
        }

        SettingValues.CheckType<T>(setting);
        foreach (var resolver in settingValueResolver.Resolvers)
        {
            if (setting.Providers.Count > 0 && !setting.Providers.Contains(resolver.GetProviderName()))
            {
                continue;
            }

            var result = await resolver.TryResolveAsync<T>(setting);
            if (result.Found)
            {
                return result.Value;
            }
        }

        return default;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, object?>> ResolveManyAsync(IEnumerable<string> names)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        var pending = new Dictionary<string, SettingDefinition>(StringComparer.Ordinal);
        foreach (var name in names.Distinct(StringComparer.Ordinal))
        {
            values.Add(name, null);
            var definition = await definitionStore.FindAsync(name);
            if (definition is not null)
            {
                pending.Add(name, definition);
            }
        }

        foreach (var provider in settingValueResolver.Resolvers)
        {
            if (pending.Count == 0)
            {
                break;
            }

            var eligible = pending.Values
                .Where(d => d.Providers.Count == 0 || d.Providers.Contains(provider.GetProviderName()))
                .ToArray();
            if (eligible.Length == 0)
            {
                continue;
            }

            if (provider is IBatchSettingValueResolver batch)
            {
                var found = await batch.ResolveManyAsync(eligible);
                // Ignore keys outside the eligible definitions, including unsolicited secret values.
                foreach (var definition in eligible)
                {
                    if (found.TryGetValue(definition.Name, out var value))
                    {
                        values[definition.Name] = value;
                        pending.Remove(definition.Name);
                    }
                }
            }
            else
            {
                foreach (var definition in eligible)
                {
                    var result = await provider.TryResolveAsync<object>(definition);
                    if (!result.Found)
                    {
                        continue;
                    }

                    values[definition.Name] = result.Value;
                    pending.Remove(definition.Name);
                }
            }
        }

        return values;
    }
}
