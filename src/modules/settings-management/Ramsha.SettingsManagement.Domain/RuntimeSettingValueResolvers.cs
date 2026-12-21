using Ramsha.Security.Users;
using Ramsha.Settings;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Runtime setting value resolver reading global (<c>"G"</c>) overrides from <see cref="ISettingStore"/>.
/// </summary>
public class GlobalSettingValueResolver(ISettingStore store) : SettingValueResolver("G"), IBatchSettingValueResolver, ISettingValueSource
{
    /// <inheritdoc />
    public virtual Task<IReadOnlyDictionary<string, object?>> ResolveManyAsync(IReadOnlyList<SettingDefinition> definitions)
        => GetType() == typeof(GlobalSettingValueResolver)
            ? RuntimeSettingBatch.ReadAsync(store, definitions, "G", string.Empty)
            : RuntimeSettingBatch.ReadLegacyAsync(this, definitions);

    /// <inheritdoc />
    public virtual Task<string?> GetSourceKeyAsync(SettingDefinition definition)
        => Task.FromResult<string?>(GetType() == typeof(GlobalSettingValueResolver) ? string.Empty : null);

    /// <inheritdoc />
    public override async Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => (await TryResolveAsync<T>(def)).Value;

    /// <inheritdoc />
    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
        => store.TryGetValueAsync<T>(def, "G", string.Empty);
}

/// <summary>
/// Runtime setting value resolver reading per-user (<c>"U"</c>) overrides for the authenticated user.
/// </summary>
public class UserSettingValueResolver(ISettingStore store, ICurrentUser user) : SettingValueResolver("U"), IBatchSettingValueResolver, ISettingValueSource
{
    /// <inheritdoc />
    public virtual Task<IReadOnlyDictionary<string, object?>> ResolveManyAsync(IReadOnlyList<SettingDefinition> definitions)
    {
        if (GetType() != typeof(UserSettingValueResolver))
        {
            return RuntimeSettingBatch.ReadLegacyAsync(this, definitions);
        }

        var id = user.Id;
        return !user.IsAuthenticated() || string.IsNullOrWhiteSpace(id)
            ? Task.FromResult<IReadOnlyDictionary<string, object?>>(new Dictionary<string, object?>())
            : RuntimeSettingBatch.ReadAsync(store, definitions, "U", id);
    }

    /// <inheritdoc />
    public virtual Task<string?> GetSourceKeyAsync(SettingDefinition definition)
        => Task.FromResult(GetType() == typeof(UserSettingValueResolver) && user.IsAuthenticated() ? user.Id : null);

    /// <inheritdoc />
    public override async Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => (await TryResolveAsync<T>(def)).Value;

    /// <inheritdoc />
    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
        => !user.IsAuthenticated() || string.IsNullOrWhiteSpace(user.Id)
            ? Task.FromResult(new SettingResolution<T>(false, default))
            : store.TryGetValueAsync<T>(def, "U", user.Id);
}

internal static class RuntimeSettingBatch
{
    public static async Task<IReadOnlyDictionary<string, object?>> ReadLegacyAsync(
        ISettingValueResolver resolver,
        IReadOnlyList<SettingDefinition> definitions)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            var value = await resolver.TryResolveAsync<object>(definition);
            if (value.Found)
            {
                values.Add(definition.Name, value.Value);
            }
        }

        return values;
    }

    public static async Task<IReadOnlyDictionary<string, object?>> ReadAsync(
        ISettingStore store,
        IReadOnlyList<SettingDefinition> definitions,
        string provider,
        string key)
    {
        if (store is IBatchSettingStore batch)
        {
            return await batch.GetValuesAsync(definitions, provider, key);
        }

        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            var result = await store.TryGetValueAsync<object>(definition, provider, key);
            if (result.Found)
            {
                values.Add(definition.Name, result.Value);
            }
        }

        return values;
    }
}
