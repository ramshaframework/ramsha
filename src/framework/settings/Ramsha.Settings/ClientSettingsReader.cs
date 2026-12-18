namespace Ramsha.Settings;

public interface IClientSettingsReader
{
    Task<IReadOnlyDictionary<string, object?>> GetAsync();
}

/// <summary>Never export management GetAllAsync to a browser. Only explicit client-safe definitions belong here.</summary>
public class ClientSettingsReader(ISettingDefinitionStore definitions, ISettingResolver resolver) : IClientSettingsReader
{
    public async Task<IReadOnlyDictionary<string, object?>> GetAsync()
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var definition in await definitions.GetAllAsync())
            if (definition.IsVisibleToClients && !definition.IsEncrypted)
                values[definition.Name] = SettingValues.ForTransport(await resolver.ResolveAsync<object>(definition.Name), definition);
        return values;
    }
}
