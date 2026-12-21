namespace Ramsha.Settings;

/// <summary>
/// Definition catalog consumed by runtime and management. Replace or decorate this contract to
/// combine code and persisted definitions in the future; consumers must not depend on the in-memory store.
/// </summary>
public interface ISettingDefinitionStore
{
    /// <summary>
    /// Finds a setting definition by unique name, or returns <see langword="null"/>.
    /// </summary>
    /// <param name="name">The setting name.</param>
    Task<SettingDefinition?> FindAsync(string name);

    /// <summary>
    /// Returns all registered setting definitions.
    /// </summary>
    Task<IReadOnlyList<SettingDefinition>> GetAllAsync();

    /// <summary>
    /// Returns all registered setting group definitions.
    /// Override in custom stores to retain group metadata and empty groups.
    /// </summary>
    async Task<IReadOnlyList<SettingGroupDefinition>> GetGroupsAsync()
        => (await GetAllAsync())
            .Where(d => d.GroupName is not null)
            .GroupBy(d => d.GroupName!, StringComparer.Ordinal)
            .Select(g => new SettingGroupDefinition(g.Key) { SettingDefinitions = g.ToList() })
            .ToArray();

    /// <summary>
    /// Finds a setting group definition by unique name, or returns <see langword="null"/>.
    /// </summary>
    /// <param name="name">The group name.</param>
    async Task<SettingGroupDefinition?> FindGroupAsync(string name)
        => (await GetGroupsAsync()).SingleOrDefault(g => g.Name == name);

    /// <summary>
    /// Returns setting definitions belonging directly to the specified group.
    /// </summary>
    /// <param name="name">The group name.</param>
    async Task<IReadOnlyList<SettingDefinition>> GetByGroupAsync(string name)
        => (await GetAllAsync()).Where(d => d.GroupName == name).ToArray();

    /// <summary>
    /// Returns setting definitions belonging to the specified group and optionally its descendant groups.
    /// </summary>
    /// <param name="name">The root group name.</param>
    /// <param name="includeChildren">Whether to include settings from descendant groups.</param>
    async Task<IReadOnlyList<SettingDefinition>> GetByGroupAsync(string name, bool includeChildren)
    {
        if (!includeChildren)
        {
            return await GetByGroupAsync(name);
        }

        var names = SettingGroupHierarchy.SelectNames(await GetGroupsAsync(), name, true);
        return (await GetAllAsync())
            .Where(d => d.GroupName is not null && names.Contains(d.GroupName))
            .ToArray();
    }
}
