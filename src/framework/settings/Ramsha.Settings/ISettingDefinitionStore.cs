namespace Ramsha.Settings;

/// <summary>Definition catalog consumed by runtime and management. Replace/decorate this contract to
/// combine code and persisted definitions in the future; consumers must not depend on the in-memory store.</summary>
public interface ISettingDefinitionStore
{
    Task<SettingDefinition?> FindAsync(string name);
    Task<IReadOnlyList<SettingDefinition>> GetAllAsync();

    // Defaults keep existing custom stores compatible. Override to retain metadata and empty groups.
    async Task<IReadOnlyList<SettingGroupDefinition>> GetGroupsAsync()
        => (await GetAllAsync()).Where(d => d.GroupName is not null)
            .GroupBy(d => d.GroupName!, StringComparer.Ordinal)
            .Select(g => new SettingGroupDefinition(g.Key) { SettingDefinitions = g.ToList() }).ToArray();

    async Task<SettingGroupDefinition?> FindGroupAsync(string name)
        => (await GetGroupsAsync()).SingleOrDefault(g => g.Name == name);

    async Task<IReadOnlyList<SettingDefinition>> GetByGroupAsync(string name)
        => (await GetAllAsync()).Where(d => d.GroupName == name).ToArray();
}
