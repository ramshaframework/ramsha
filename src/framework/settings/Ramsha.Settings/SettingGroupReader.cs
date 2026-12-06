namespace Ramsha.Settings;

/// <summary>Trusted server-only reads using the runtime provider chain. May contain decrypted secrets;
/// never serialize this result directly to HTTP or a client configuration payload.</summary>
public interface ISettingGroupReader
{
    Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName);
}

public class SettingGroupReader(ISettingDefinitionStore definitions, ISettingResolver resolver) : ISettingGroupReader
{
    public async Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName)
    {
        if (await definitions.FindGroupAsync(groupName) is null)
            throw new KeyNotFoundException($"Setting group '{groupName}' was not found.");
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var definition in await definitions.GetByGroupAsync(groupName))
            values.Add(definition.Name, await resolver.ResolveAsync<object>(definition.Name));
        return values;
    }
}
