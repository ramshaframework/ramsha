using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Trusted server-side management API. HTTP/application callers must authorize the requested scope.
/// </summary>
public class SettingManager(
    ISettingDefinitionStore settingDefinition,
    ISettingManagerStore managerStore,
    IOptions<SettingsManagementOptions> options,
    IServiceProvider serviceProvider) : RamshaDomainManager, ISettingManager
{
    /// <summary>Gets the resolved collection of registered setting management resolvers.</summary>
    protected List<ISettingManagerResolver> Resolvers => resolvers.Value;

    private readonly Lazy<List<ISettingManagerResolver>> resolvers = new(() =>
    {
        var list = options.Value.ManagerResolvers.Select(t => (ISettingManagerResolver)serviceProvider.GetRequiredService(t)).ToList();
        if (list.GroupBy(r => r.GetProviderName()).Any(g => g.Count() > 1))
        {
            throw new InvalidOperationException("Duplicate setting management provider.");
        }

        return list;
    }, true);

    private (ISettingManagerResolver Resolver, string Key) Scope(string name, string? key)
    {
        SettingProviderScope.Validate(name, key);
        var resolver = Resolvers.FirstOrDefault(r => r.GetProviderName() == name)
            ?? throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.UnknownSettingManagementProvider);
        var normalized = resolver.NormalizeProviderKey(key);
        SettingProviderScope.Validate(name, normalized);
        return (resolver, normalized);
    }

    private async Task<SettingDefinition> Definition(string name, string provider)
    {
        var definition = await settingDefinition.FindAsync(name)
            ?? throw new RamshaErrorException((RamshaResultStatus)404).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.SettingDefinitionNotFound);
        if (definition.Providers.Count > 0 && !definition.Providers.Contains(provider))
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.ProviderIsNotAllowedForThisSetting);
        }

        return definition;
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string settingName, string providerName, string? providerKey)
    {
        var scope = Scope(providerName, providerKey);
        await Definition(settingName, providerName);
        await managerStore.DeleteAsync(settingName, providerName, scope.Key);
    }

    /// <inheritdoc />
    public async Task<List<SettingValue>> GetAllAsync(string providerName, string? providerKey)
    {
        var scope = Scope(providerName, providerKey);
        var definitions = (await settingDefinition.GetAllAsync())
            .Where(d => d.Providers.Count == 0 || d.Providers.Contains(providerName));
        return await managerStore.GetAllAsync(definitions, providerName, scope.Key);
    }

    /// <inheritdoc />
    public async Task<object?> GetValueAsync(string settingName, string providerName, string? providerKey)
    {
        var scope = Scope(providerName, providerKey);
        var definition = await Definition(settingName, providerName);
        return await scope.Resolver.GetValueAsync(definition, scope.Key) ?? definition.DefaultValue;
    }

    /// <inheritdoc />
    public async Task<T?> GetValueAsync<T>(string settingName, string providerName, string? providerKey)
    {
        // Read presence through the object path so absent bool/int overrides use the declared default.
        var scope = Scope(providerName, providerKey);
        var definition = await Definition(settingName, providerName);
        SettingValues.CheckType<T>(definition);
        var value = await scope.Resolver.GetValueAsync(definition, scope.Key);
        if (value is null)
        {
            return (T?)definition.DefaultValue;
        }

        // Preserve custom resolvers whose untyped path returns JsonNode/another
        // transport representation while their typed path returns the CLR value.
        return value is T typed ? typed : await scope.Resolver.GetValueAsync<T>(definition, scope.Key);
    }

    /// <inheritdoc />
    public async Task SetAsync(string settingName, string? jsonSettingValue, string providerName, string? providerKey, bool replaceExist = true)
    {
        var scope = Scope(providerName, providerKey);
        var definition = await Definition(settingName, providerName);
        var validators = serviceProvider.GetServices<ISettingValueValidator>().ToArray();
        if (definition.Options is not null || validators.Length > 0)
        {
            var value = jsonSettingValue is null || jsonSettingValue.Trim() == "null" ? null : SettingValues.Parse(jsonSettingValue, definition);
            await SettingValueValidation.ValidateAsync(
                definition,
                value,
                providerName,
                scope.Key,
                serviceProvider.GetService<ISettingOptionsService>() ?? new SettingOptionsService(serviceProvider),
                validators);
        }

        await scope.Resolver.SetAsync(definition, jsonSettingValue, scope.Key, replaceExist);
    }

    /// <inheritdoc />
    public async Task SetAsync<T>(string settingName, T? settingValue, string providerName, string? providerKey, bool replaceExist = true)
    {
        var definition = await Definition(settingName, providerName);
        SettingValues.CheckType<T>(definition);
        await SetAsync(settingName, SettingValues.Serialize(settingValue, definition), providerName, providerKey, replaceExist);
    }
}
