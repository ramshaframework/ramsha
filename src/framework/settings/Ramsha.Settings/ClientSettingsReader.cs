namespace Ramsha.Settings;

/// <summary>
/// Reads only settings explicitly marked safe for client/browser delivery.
/// </summary>
public interface IClientSettingsReader
{
    /// <summary>
    /// Returns a map of setting names to resolved values for all non-encrypted, client-visible settings.
    /// </summary>
    Task<IReadOnlyDictionary<string, object?>> GetAsync();
}

/// <summary>
/// Never export management <c>GetAllAsync</c> to a browser. Only explicit client-safe definitions belong here.
/// </summary>
/// <param name="definitions">The setting definition catalog.</param>
/// <param name="resolver">The runtime setting value resolver.</param>
public class ClientSettingsReader(
    ISettingDefinitionStore definitions,
    ISettingResolver resolver) : IClientSettingsReader
{
    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, object?>> GetAsync()
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var definition in await definitions.GetAllAsync())
        {
            if (definition.IsVisibleToClients && !definition.IsEncrypted)
            {
                values[definition.Name] = SettingValues.ForTransport(
                    await resolver.ResolveAsync<object>(definition.Name),
                    definition);
            }
        }

        return values;
    }
}
