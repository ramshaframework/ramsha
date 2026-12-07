namespace Ramsha.Settings;

public interface ISettingResolver
{
    Task<T?> ResolveAsync<T>(string name);

    // Compatibility path for custom resolvers. The built-in resolver batches capable value providers.
    async Task<IReadOnlyDictionary<string, object?>> ResolveManyAsync(IEnumerable<string> names)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var name in names.Distinct(StringComparer.Ordinal)) values.Add(name, await ResolveAsync<object>(name));
        return values;
    }
}
