using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ramsha.Settings;

public class InMemorySettingDefinitionStore : ISettingDefinitionStore
{
    private readonly Lazy<Dictionary<string, SettingDefinition>> definitions;
    public InMemorySettingDefinitionStore(IServiceProvider services, IOptions<RamshaSettingsOptions> options)
    {
        definitions = new(() =>
        {
            using var scope = services.CreateScope();
            var context = new SettingDefinitionContext();
            foreach (var type in options.Value.DefinitionProviders.Distinct())
                ((ISettingDefinitionProvider)scope.ServiceProvider.GetRequiredService(type)).Define(context);
            var result = new Dictionary<string, SettingDefinition>(StringComparer.Ordinal);
            foreach (var definition in context.RootSetting.Values.Concat(context.Groups.Values.SelectMany(g => g.SettingDefinitions)))
            {
                if (string.IsNullOrWhiteSpace(definition.Name) || definition.Name.Length > 192)
                    throw new InvalidOperationException("Setting names must contain 1 to 192 characters.");
                if (definition.IsEncrypted && (definition.IsVisibleToClients || definition.IsUserEditable || definition.DefaultValue is not null))
                    throw new InvalidOperationException($"Encrypted setting '{definition.Name}' cannot be public, self-editable, or contain a plaintext default.");
                if (definition.DefaultValue is not null && !definition.ValueType.IsInstanceOfType(definition.DefaultValue))
                    throw new InvalidOperationException($"Invalid default for setting '{definition.Name}'.");
                if (!result.TryAdd(definition.Name, definition))
                    throw new InvalidOperationException($"Duplicate setting definition '{definition.Name}'.");
            }
            return result;
        }, true);
    }
    public Task<SettingDefinition?> FindAsync(string name)
        => Task.FromResult(definitions.Value.TryGetValue(name, out var definition) ? definition : null);
    public Task<IReadOnlyList<SettingDefinition>> GetAllAsync()
        => Task.FromResult<IReadOnlyList<SettingDefinition>>(definitions.Value.Values.ToArray());
}
