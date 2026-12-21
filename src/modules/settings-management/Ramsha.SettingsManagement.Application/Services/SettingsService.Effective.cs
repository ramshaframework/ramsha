using Microsoft.Extensions.DependencyInjection;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Application;

public partial class SettingsService
{
    /// <inheritdoc />
    public async Task<SettingEffectiveValueDto> GetEffectiveAsync(
        string settingName,
        string providerName,
        string? providerKey,
        SettingEffectiveContext? context = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var target = await Scope(providerName, providerKey);
        var definition = await Definition(settingName, providerName, target.Admin);
        await ItemAccess(definition, providerName, target.Key, SettingManagementOperation.Read);
        var resource = new SettingManagementResource(
            SettingManagementOperation.Read,
            providerName,
            target.Key,
            definition.Name,
            definition.GroupName,
            definition.IsEncrypted,
            definition.IsUserEditable)
        {
            EffectiveContext = context
        };
        await Access.AuthorizeAsync(resource);

        var integrations = services.GetServices<ISettingEffectiveScopeProvider>().Where(p => p.Supports(providerName)).ToArray();
        if (integrations.Length > 1)
        {
            throw new InvalidOperationException("Duplicate effective setting scope provider.");
        }

        var chain = integrations.Length == 1
            ? await integrations[0].GetScopesAsync(providerName, target.Key, context, cancellationToken)
            : DefaultEffectiveScopes(providerName, target.Key, context);
        if (chain.Count == 0 || chain[0] != new SettingEffectiveScope(providerName, target.Key) ||
            chain.Distinct().Count() != chain.Count || chain.Any(s => s.ProviderName is "C" or "M"))
        {
            throw new InvalidOperationException("Invalid effective setting scope chain.");
        }

        // Resolve every scope before reading any values, even when U has an override:
        // malformed/inaccessible contexts must not become conditionally accepted.
        var resolvers = options.Value.ManagerResolvers
            .Select(type => (ISettingManagerResolver)services.GetRequiredService(type)).ToArray();
        var sources = chain.Select(scope =>
        {
            SettingProviderScope.Validate(scope.ProviderName, scope.ProviderKey);
            var resolver = resolvers.SingleOrDefault(r => r.GetProviderName() == scope.ProviderName)
                ?? throw InvalidEffectiveContext();
            return (Scope: new SettingEffectiveScope(scope.ProviderName, resolver.NormalizeProviderKey(scope.ProviderKey)), Resolver: resolver);
        }).ToArray();

        var present = await target.Resolver.HasValueAsync(definition, target.Key);
        async Task<bool> Can(SettingManagementOperation operation)
        {
            try
            {
                await ItemAccess(definition, providerName, target.Key, operation);
                return true;
            }
            catch (RamshaErrorException error) when ((int)error.Status == 403)
            {
                return false;
            }
        }

        var canEdit = await Can(SettingManagementOperation.Write);
        var canReset = present && await Can(SettingManagementOperation.Reset);
        // Do not decrypt, resolve, or disclose provenance for secret values.
        if (definition.IsEncrypted)
        {
            return new(settingName, providerName, target.Key, null, null, null, present, null, true, canEdit, canReset);
        }

        object? effective = null;
        object? stored = null;
        var found = false;
        SettingEffectiveSourceDto? source = null;
        foreach (var item in sources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (definition.Providers.Count > 0 && !definition.Providers.Contains(item.Scope.ProviderName))
            {
                continue;
            }

            var value = await item.Resolver.GetValueAsync(definition, item.Scope.ProviderKey);
            // Persisted null is reset; false/zero/empty string remain present values.
            if (value is null)
            {
                continue;
            }

            effective = value;
            if (item.Scope == sources[0].Scope)
            {
                stored = value;
            }

            found = true;
            var sourceKey = item.Resolver is ISettingManagerValueSource keyed
                ? await keyed.GetSourceKeyAsync(definition, item.Scope.ProviderKey)
                : null;
            source = new(item.Scope.ProviderName, sourceKey);
            break;
        }

        if (!found)
        {
            // Only the configured C/M tail participates. Never run ambient U/Org
            // runtime resolvers for an explicit management target.
            foreach (var resolver in services.GetRequiredService<ISettingValueResolverManager>().Resolvers
                .Where(r => r.GetProviderName() is "C" or "M"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (definition.Providers.Count > 0 && !definition.Providers.Contains(resolver.GetProviderName()))
                {
                    continue;
                }

                var value = await resolver.TryResolveAsync<object>(definition);
                if (!value.Found)
                {
                    continue;
                }

                effective = value.Value;
                found = true;
                var key = resolver is ISettingValueSource keyed ? await keyed.GetSourceKeyAsync(definition) : null;
                source = new(resolver.GetProviderName(), key);
                break;
            }
        }

        if (source is not null)
        {
            try
            {
                await Access.AuthorizeAsync(resource with { EffectiveSource = source });
            }
            catch (RamshaErrorException error) when ((int)error.Status == 403)
            {
                source = null;
            }
        }

        return new(
            settingName,
            providerName,
            target.Key,
            found,
            SettingValues.ForTransport(effective, definition),
            source,
            present,
            SettingValues.ForTransport(stored, definition),
            false,
            canEdit,
            canReset);
    }

    private static IReadOnlyList<SettingEffectiveScope> DefaultEffectiveScopes(
        string provider,
        string key,
        SettingEffectiveContext? context)
    {
        if (provider == "G" && context is null)
        {
            return [new("G", key)];
        }

        if (provider == "U" && context is { ProviderName: "G" } && string.IsNullOrEmpty(context.ProviderKey))
        {
            return [new("U", key), new("G", string.Empty)];
        }

        throw InvalidEffectiveContext();
    }

    private static RamshaErrorException InvalidEffectiveContext()
        => new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(
            SettingsManagementMessageKeys.InvalidEffectiveSettingsContext);
}
