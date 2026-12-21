namespace Ramsha.Settings;

/// <summary>
/// Trusted server-only reads using the runtime provider chain. May contain decrypted secrets;
/// never serialize this result directly to HTTP or a client configuration payload.
/// </summary>
public interface ISettingGroupReader
{
    /// <summary>
    /// Resolves all settings belonging directly to <paramref name="groupName"/>.
    /// </summary>
    /// <param name="groupName">The logical group name.</param>
    Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName);

    /// <summary>
    /// Resolves settings belonging to <paramref name="groupName"/> and optionally its descendant groups.
    /// </summary>
    /// <param name="groupName">The logical group name.</param>
    /// <param name="includeChildren">Whether to include descendant groups.</param>
    Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName, bool includeChildren)
        => !includeChildren
            ? GetAsync(groupName)
            : throw new NotSupportedException("This group reader does not support descendants.");
}

/// <summary>
/// Default <see cref="ISettingGroupReader"/> implementation backed by <see cref="ISettingDefinitionStore"/>
/// and <see cref="ISettingResolver"/>.
/// </summary>
/// <param name="definitions">The setting definition store.</param>
/// <param name="resolver">The runtime setting resolver.</param>
public class SettingGroupReader(
    ISettingDefinitionStore definitions,
    ISettingResolver resolver) : ISettingGroupReader
{
    /// <inheritdoc />
    public Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName)
        => GetAsync(groupName, false);

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, object?>> GetAsync(string groupName, bool includeChildren)
    {
        if (await definitions.FindGroupAsync(groupName) is null)
        {
            throw new KeyNotFoundException($"Setting group '{groupName}' was not found.");
        }

        var selected = includeChildren
            ? await definitions.GetByGroupAsync(groupName, true)
            : await definitions.GetByGroupAsync(groupName);

        return await resolver.ResolveManyAsync(selected.Select(d => d.Name));
    }
}
