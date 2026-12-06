namespace Ramsha.Settings;

/// <summary>Trusted server-only reads using the runtime provider chain. May contain decrypted secrets;
/// never serialize this result directly to HTTP or a client configuration payload.</summary>
public interface ISettingGroupReader
{
    Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName);
    Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName, bool includeChildren)
        => !includeChildren ? GetAsync(groupName) : throw new NotSupportedException("This group reader does not support descendants.");
}

public class SettingGroupReader(ISettingDefinitionStore definitions, ISettingResolver resolver) : ISettingGroupReader
{
    public Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName) => GetAsync(groupName, false);

    public async Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName, bool includeChildren)
    {
        if (await definitions.FindGroupAsync(groupName) is null)
            throw new KeyNotFoundException($"Setting group '{groupName}' was not found.");
        var selected = includeChildren ? await definitions.GetByGroupAsync(groupName, true) : await definitions.GetByGroupAsync(groupName);
        return await resolver.ResolveManyAsync(selected.Select(d => d.Name));
    }
}
