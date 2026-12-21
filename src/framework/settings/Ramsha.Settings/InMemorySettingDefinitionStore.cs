using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ramsha.Settings;

/// <summary>
/// Default thread-safe <see cref="ISettingDefinitionStore"/> built lazily from registered
/// <see cref="ISettingDefinitionProvider"/> implementations.
/// </summary>
public class InMemorySettingDefinitionStore : ISettingDefinitionStore
{
    private readonly Lazy<(Dictionary<string, SettingDefinition> Definitions, Dictionary<string, SettingGroupDefinition> Groups)> _catalog;

    /// <summary>
    /// Initializes a new instance of <see cref="InMemorySettingDefinitionStore"/>.
    /// </summary>
    /// <param name="services">The root service provider used to create a scope for definition providers.</param>
    /// <param name="options">Configured settings options containing provider types.</param>
    public InMemorySettingDefinitionStore(IServiceProvider services, IOptions<RamshaSettingsOptions> options)
    {
        _catalog = new(() =>
        {
            using var scope = services.CreateScope();
            var context = new SettingDefinitionContext();
            foreach (var type in options.Value.DefinitionProviders.Distinct())
            {
                ((ISettingDefinitionProvider)scope.ServiceProvider.GetRequiredService(type)).Define(context);
            }

            context.ApplyConfigurations();

            foreach (var group in context.Groups.Values)
            {
                if (string.IsNullOrWhiteSpace(group.Name) || group.Name.Length > 192)
                {
                    throw new InvalidOperationException("Setting group names must contain 1 to 192 characters.");
                }
            }

            var result = new Dictionary<string, SettingDefinition>(StringComparer.Ordinal);
            foreach (var definition in context.RootSetting.Values.Concat(context.Groups.Values.SelectMany(g => g.SettingDefinitions)))
            {
                if (string.IsNullOrWhiteSpace(definition.Name) || definition.Name.Length > 192)
                {
                    throw new InvalidOperationException("Setting names must contain 1 to 192 characters.");
                }

                if (definition.IsEncrypted && (definition.IsVisibleToClients || definition.IsUserEditable || definition.DefaultValue is not null))
                {
                    throw new InvalidOperationException(
                        $"Encrypted setting '{definition.Name}' cannot be public, self-editable, or contain a plaintext default.");
                }

                if (definition.DefaultValue is not null && !definition.ValueType.IsInstanceOfType(definition.DefaultValue))
                {
                    throw new InvalidOperationException($"Invalid default for setting '{definition.Name}'.");
                }

                SettingOptionRules.ValidateDefinition(definition);
                if (!result.TryAdd(definition.Name, definition))
                {
                    throw new InvalidOperationException($"Duplicate setting definition '{definition.Name}'.");
                }
            }

            // Preserve existing root definitions that specify GroupName directly.
            foreach (var definition in result.Values.Where(d => d.GroupName is not null))
            {
                if (string.IsNullOrWhiteSpace(definition.GroupName) || definition.GroupName.Length > 192)
                {
                    throw new InvalidOperationException("Setting group names must contain 1 to 192 characters.");
                }

                context.Groups.TryAdd(definition.GroupName, new SettingGroupDefinition(definition.GroupName));
            }

            foreach (var group in context.Groups.Values)
            {
                group.SettingDefinitions = result.Values.Where(d => d.GroupName == group.Name).ToList();
            }

            SettingGroupHierarchy.Validate(context.Groups.Values.ToArray());
            return (result, context.Groups);
        }, true);
    }

    /// <inheritdoc />
    public Task<SettingDefinition?> FindAsync(string name)
        => Task.FromResult(_catalog.Value.Definitions.TryGetValue(name, out var definition) ? definition : null);

    /// <inheritdoc />
    public Task<IReadOnlyList<SettingDefinition>> GetAllAsync()
        => Task.FromResult<IReadOnlyList<SettingDefinition>>(_catalog.Value.Definitions.Values.ToArray());

    /// <inheritdoc />
    public Task<IReadOnlyList<SettingGroupDefinition>> GetGroupsAsync()
        => Task.FromResult<IReadOnlyList<SettingGroupDefinition>>(_catalog.Value.Groups.Values.ToArray());

    /// <inheritdoc />
    public Task<SettingGroupDefinition?> FindGroupAsync(string name)
        => Task.FromResult(_catalog.Value.Groups.TryGetValue(name, out var group) ? group : null);

    /// <inheritdoc />
    public Task<IReadOnlyList<SettingDefinition>> GetByGroupAsync(string name)
        => Task.FromResult<IReadOnlyList<SettingDefinition>>(
            _catalog.Value.Definitions.Values.Where(d => d.GroupName == name).ToArray());

    /// <inheritdoc />
    public Task<IReadOnlyList<SettingDefinition>> GetByGroupAsync(string name, bool includeChildren)
    {
        var names = SettingGroupHierarchy.SelectNames(_catalog.Value.Groups.Values.ToArray(), name, includeChildren);
        return Task.FromResult<IReadOnlyList<SettingDefinition>>(
            _catalog.Value.Definitions.Values
                .Where(d => d.GroupName is not null && names.Contains(d.GroupName))
                .ToArray());
    }
}
