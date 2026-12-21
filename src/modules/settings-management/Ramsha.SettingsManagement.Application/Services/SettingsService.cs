using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Common.Application;
using Ramsha.Security.Claims;
using Ramsha.Security.Users;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Application;

/// <summary>
/// Authorizes every entry point, including non-HTTP calls. Domain managers remain trusted server APIs.
/// </summary>
public partial class SettingsService(
    ISettingManager manager,
    ISettingDefinitionStore definitions,
    ICurrentUser currentUser,
    IPrincipalAccessor principal,
    IAuthorizationService authorization,
    IOptions<SettingsManagementOptions> options,
    IServiceProvider services) : RamshaService, ISettingsService
{
    // Preserve the existing constructor. Directly constructed services use the same secure default.
    private ISettingManagementAuthorizer Access => services.GetService<ISettingManagementAuthorizer>()
        ?? new SettingManagementAuthorizer(principal, currentUser, authorization);

    private ISettingOptionsService OptionService => services.GetService<ISettingOptionsService>() ?? new SettingOptionsService(services);

    private SettingOptionDto OptionDto(SettingOption option)
        => new(
            (System.Text.Json.JsonElement)option.Value,
            option.LocalizableDisplayName?.Localize(services) ?? option.DisplayName ?? option.Value.ToString()!,
            option.LocalizableDescription?.Localize(services) ?? option.Description,
            option.Order,
            option.IsEnabled,
            option.IsStale);

    private async Task<SettingDefinitionDto> DefinitionDto(SettingDefinition d, string providerName, string providerKey)
    {
        SettingOptionsDto? metadata = null;
        if (d.Options is { } options)
        {
            var loaded = options.Source == SettingOptionsSource.Static || options.InlineLimit > 0;
            var page = !loaded
                ? new SettingOptionsPage([], true)
                : options.Source == SettingOptionsSource.Static
                    ? new SettingOptionsPage(SettingOptionRules.Normalize(d, options.Items))
                    : await OptionService.GetAsync(d, providerName, providerKey, new(Take: options.InlineLimit));
            metadata = new(
                options.SelectionMode.ToString(),
                options.Source.ToString(),
                options.SourceKey,
                options.AllowEmpty,
                page.Items.Select(OptionDto).ToArray(),
                loaded,
                page.HasMore);
        }

        return new(
            d.Name,
            d.GroupName,
            d.ValueType.FullName ?? d.ValueType.Name,
            d.IsEncrypted ? null : SettingValues.ForTransport(d.DefaultValue, d),
            d.LocalizableDescription?.Localize(services) ?? d.Description,
            d.IsEncrypted,
            d.IsVisibleToClients,
            d.IsUserEditable,
            d.Providers.ToArray())
        {
            DisplayName = d.LocalizableDisplayName?.Localize(services) ?? d.DisplayName,
            ShowInSettingsEditor = d.ShowInSettingsEditor,
            Editor = d.Editor,
            Options = metadata
        };
    }

    /// <inheritdoc />
    public async Task<SettingOptionsPageDto> GetOptionsAsync(
        string settingName,
        string providerName,
        string? providerKey,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        var scope = await Scope(providerName, providerKey);
        var definition = await Definition(settingName, providerName, scope.Admin);
        await ItemAccess(definition, providerName, scope.Key, SettingManagementOperation.Read);
        var page = await OptionService.GetAsync(definition, providerName, scope.Key, new(search, skip, take), cancellationToken);
        return new(page.Items.Select(OptionDto).ToArray(), page.HasMore);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SettingOptionDto>> LookupOptionsAsync(
        string settingName,
        string providerName,
        string? providerKey,
        IReadOnlyList<System.Text.Json.JsonElement> values,
        CancellationToken cancellationToken = default)
    {
        var scope = await Scope(providerName, providerKey);
        var definition = await Definition(settingName, providerName, scope.Admin);
        await ItemAccess(definition, providerName, scope.Key, SettingManagementOperation.Read);
        return (await OptionService.LookupAsync(definition, providerName, scope.Key, values, cancellationToken))
            .Select(OptionDto).ToArray();
    }

    private async Task<(bool Admin, string Key, ISettingManagerResolver Resolver)> Scope(
        string provider,
        string? key,
        SettingManagementOperation operation = SettingManagementOperation.Read,
        string? groupName = null)
    {
        if (principal.Principal?.Identity?.IsAuthenticated != true)
        {
            throw new RamshaErrorException((RamshaResultStatus)401).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.AuthenticationIsRequired);
        }

        SettingProviderScope.Validate(provider, key);
        var resolvers = options.Value.ManagerResolvers
            .Select(type => (ISettingManagerResolver)services.GetRequiredService(type)).ToArray();
        if (resolvers.GroupBy(r => r.GetProviderName()).Any(g => g.Count() > 1))
        {
            throw new InvalidOperationException("Duplicate setting management provider.");
        }

        var resolver = resolvers.SingleOrDefault(r => r.GetProviderName() == provider)
            ?? throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.UnknownSettingManagementProvider);
        var normalized = resolver.NormalizeProviderKey(key);
        SettingProviderScope.Validate(provider, normalized);
        var access = await Access.AuthorizeAsync(new(operation, provider, normalized, GroupName: groupName));
        return (access.IsPrivileged, normalized!, resolver);
    }

    private async Task<SettingManagementAccess> ItemAccess(
        SettingDefinition d,
        string provider,
        string key,
        SettingManagementOperation operation)
    {
        var result = await Access.AuthorizeAsync(new(operation, provider, key, d.Name, d.GroupName, d.IsEncrypted, d.IsUserEditable));
        if (operation is SettingManagementOperation.Write or SettingManagementOperation.Reset)
        {
            foreach (var guard in services.GetServices<ISettingMutationGuard>())
            {
                await guard.AuthorizeAsync(d, provider, key, operation == SettingManagementOperation.Reset);
            }
        }

        return result;
    }

    private async Task<bool> Visible(SettingDefinition d, string provider, string key, bool admin)
    {
        if (!CanRead(d, provider, admin))
        {
            return false;
        }

        try
        {
            await ItemAccess(d, provider, key, SettingManagementOperation.Read);
            return true;
        }
        catch (RamshaErrorException error) when ((int)error.Status == 403)
        {
            return false;
        }
    }

    private async Task<SettingDefinition[]> Readable(IEnumerable<SettingDefinition> selected, string provider, string key, bool admin)
    {
        var result = new List<SettingDefinition>();
        foreach (var d in selected)
        {
            if (await Visible(d, provider, key, admin))
            {
                result.Add(d);
            }
        }

        return result.ToArray();
    }

    private async Task<SettingDefinition> Definition(string name, string provider, bool admin)
    {
        var definition = await definitions.FindAsync(name)
            ?? throw new RamshaErrorException((RamshaResultStatus)404).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.SettingDefinitionNotFound);
        if (!admin && (!definition.IsUserEditable || definition.IsEncrypted))
        {
            throw new RamshaErrorException((RamshaResultStatus)403).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.ThisSettingIsNotSelfEditable);
        }

        if (definition.Providers.Count > 0 && !definition.Providers.Contains(provider))
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.ProviderIsNotAllowedForThisSetting);
        }

        return definition;
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string settingName, string providerName, string? providerKey)
    {
        var scope = await Scope(providerName, providerKey, SettingManagementOperation.Reset);
        var definition = await Definition(settingName, providerName, scope.Admin);
        await ItemAccess(definition, providerName, scope.Key, SettingManagementOperation.Reset);
        await manager.DeleteAsync(settingName, providerName, scope.Key);
    }

    private static bool CanRead(SettingDefinition definition, string providerName, bool admin)
        => (definition.Providers.Count == 0 || definition.Providers.Contains(providerName))
            && (admin || (definition.IsUserEditable && !definition.IsEncrypted));

    private async Task RequireGroup(string groupName)
    {
        if (string.IsNullOrWhiteSpace(groupName) || groupName.Length > 192)
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.InvalidSettingGroupName);
        }

        if (await definitions.FindGroupAsync(groupName) is null)
        {
            throw new RamshaErrorException((RamshaResultStatus)404).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.SettingGroupNotFound);
        }
    }

    /// <inheritdoc />
    public Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey)
        => GetAllAsync(providerName, providerKey, null);

    /// <inheritdoc />
    public Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName)
        => GetAllAsync(providerName, providerKey, groupName, false);

    /// <inheritdoc />
    public async Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName, bool includeChildren)
    {
        var scope = await Scope(providerName, providerKey, groupName: groupName);
        if (includeChildren && groupName is null)
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.IncludeChildrenRequiresAGroupName);
        }

        if (groupName is not null)
        {
            await RequireGroup(groupName);
        }

        var selected = groupName is null
            ? await definitions.GetAllAsync()
            : includeChildren ? await definitions.GetByGroupAsync(groupName, true) : await definitions.GetByGroupAsync(groupName);
        var allowed = await Readable(selected, providerName, scope.Key, scope.Admin);
        var batchValues = scope.Resolver is IBatchSettingManagerResolver batch && allowed.Length > 0
            ? await batch.GetValuesAsync(allowed, scope.Key)
            : null;
        var result = new List<SettingValueDto>();
        foreach (var definition in allowed)
        {
            // Exact-scope presence is independent from defaults; secrets never need to be decrypted here.
            object? stored = null;
            bool hasOverride;
            if (batchValues is not null)
            {
                hasOverride = batchValues.TryGetValue(definition.Name, out stored);
            }
            else
            {
                stored = definition.IsEncrypted ? null : await scope.Resolver.GetValueAsync(definition, scope.Key);
                hasOverride = definition.IsEncrypted
                    ? await scope.Resolver.HasValueAsync(definition, scope.Key)
                    : stored is not null;
            }

            result.Add(new(definition.Name, definition.IsEncrypted ? null : SettingValues.ForTransport(stored ?? definition.DefaultValue, definition))
            {
                IsSecret = definition.IsEncrypted,
                GroupName = definition.GroupName,
                HasOverride = hasOverride
            });
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<List<SettingGroupDto>> GetGroupsAsync(string providerName, string? providerKey)
    {
        var scope = await Scope(providerName, providerKey);
        var all = await Readable(await definitions.GetAllAsync(), providerName, scope.Key, scope.Admin);
        var result = new List<SettingGroupDto>();
        var groups = await definitions.GetGroupsAsync();
        SettingGroupHierarchy.Validate(groups);
        foreach (var group in groups)
        {
            var subtree = SettingGroupHierarchy.SelectNames(groups, group.Name, true);
            var count = all.Count(d => d.GroupName == group.Name && CanRead(d, providerName, scope.Admin));
            var total = all.Count(d => d.GroupName is not null && subtree.Contains(d.GroupName) && CanRead(d, providerName, scope.Admin));
            // Keep accessible ancestors for tree navigation without disclosing inaccessible branches.
            if (total > 0)
            {
                result.Add(new(group.Name, group.LocalizableDisplayName?.Localize(services) ?? group.DisplayName, group.LocalizableDescription?.Localize(services) ?? group.Description, count)
                {
                    ParentName = group.ParentName,
                    TotalSettingCount = total
                });
            }
        }

        return result;
    }

    /// <inheritdoc />
    public Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey)
        => GetDefinitionsAsync(groupName, providerName, providerKey, false);

    /// <inheritdoc />
    public async Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey, bool includeChildren)
    {
        var scope = await Scope(providerName, providerKey, groupName: groupName);
        await RequireGroup(groupName);
        var selected = includeChildren ? await definitions.GetByGroupAsync(groupName, true) : await definitions.GetByGroupAsync(groupName);
        var result = new List<SettingDefinitionDto>();
        foreach (var definition in await Readable(selected, providerName, scope.Key, scope.Admin))
        {
            result.Add(await DefinitionDto(definition, providerName, scope.Key));
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<object?> GetValueAsync(string settingName, string providerName, string? providerKey)
    {
        var scope = await Scope(providerName, providerKey);
        var definition = await Definition(settingName, providerName, scope.Admin);
        await ItemAccess(definition, providerName, scope.Key, SettingManagementOperation.Read);
        // Secrets are write-only at the application boundary, even for administrators.
        return definition.IsEncrypted ? null : SettingValues.ForTransport(await manager.GetValueAsync(settingName, providerName, scope.Key), definition);
    }

    /// <inheritdoc />
    public async Task SetAsync(string settingName, SetSettingInfo dto)
    {
        var reset = !dto.SettingValue.HasValue || dto.SettingValue.Value.ValueKind == System.Text.Json.JsonValueKind.Null;
        var scope = await Scope(dto.ProviderName, dto.ProviderKey, reset ? SettingManagementOperation.Reset : SettingManagementOperation.Write);
        var definition = await Definition(settingName, dto.ProviderName, scope.Admin);
        await ItemAccess(definition, dto.ProviderName, scope.Key, reset ? SettingManagementOperation.Reset : SettingManagementOperation.Write);
        await manager.SetAsync(settingName, dto.SettingValue?.GetRawText(), dto.ProviderName, scope.Key);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SettingManagementProviderDto>> GetProvidersAsync()
    {
        if (principal.Principal?.Identity?.IsAuthenticated != true)
        {
            throw new RamshaErrorException((RamshaResultStatus)401).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.AuthenticationIsRequired);
        }

        var names = options.Value.ManagerResolvers.Select(t => ((ISettingManagerResolver)services.GetRequiredService(t)).GetProviderName()).ToArray();
        if (names.Distinct(StringComparer.Ordinal).Count() != names.Length)
        {
            throw new InvalidOperationException("Duplicate setting management provider.");
        }

        var result = new List<SettingManagementProviderDto>();
        foreach (var name in names)
        {
            try
            {
                await Access.AuthorizeAsync(new(SettingManagementOperation.DiscoverProvider, name, null));
                result.Add(new(name));
            }
            catch (RamshaErrorException error) when ((int)error.Status == 403)
            {
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<SettingEditorDto> GetEditorAsync(string providerName, string? providerKey, string? groupName = null, bool includeChildren = false)
    {
        var scope = await Scope(providerName, providerKey, groupName: groupName);
        if (includeChildren && groupName is null)
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.IncludeChildrenRequiresAGroupName);
        }

        if (groupName is not null)
        {
            await RequireGroup(groupName);
        }

        var selected = groupName is null
            ? await definitions.GetAllAsync()
            : await definitions.GetByGroupAsync(groupName, includeChildren);
        var allowed = (await Readable(selected, providerName, scope.Key, scope.Admin))
            .Where(d => d.ShowInSettingsEditor).ToArray();
        var values = scope.Resolver is IBatchSettingManagerResolver batch && allowed.Length > 0
            ? await batch.GetValuesAsync(allowed, scope.Key)
            : null;
        var items = new List<SettingEditorItemDto>();
        foreach (var d in allowed)
        {
            object? stored = null;
            bool present;
            if (values is not null)
            {
                present = values.TryGetValue(d.Name, out stored);
            }
            else
            {
                present = await scope.Resolver.HasValueAsync(d, scope.Key);
                if (present && !d.IsEncrypted)
                {
                    stored = await scope.Resolver.GetValueAsync(d, scope.Key);
                }
            }

            async Task<bool> Can(SettingManagementOperation op)
            {
                try
                {
                    await ItemAccess(d, providerName, scope.Key, op);
                    return true;
                }
                catch (RamshaErrorException error) when ((int)error.Status == 403)
                {
                    return false;
                }
            }

            var dto = await DefinitionDto(d, providerName, scope.Key);
            items.Add(new(
                dto,
                d.IsEncrypted ? null : SettingValues.ForTransport(stored, d),
                present,
                await Can(SettingManagementOperation.Write),
                present && await Can(SettingManagementOperation.Reset)));
        }

        var catalog = await definitions.GetGroupsAsync();
        SettingGroupHierarchy.Validate(catalog);
        var names = allowed.Where(d => d.GroupName is not null).Select(d => d.GroupName!).ToHashSet(StringComparer.Ordinal);
        var map = catalog.ToDictionary(g => g.Name, StringComparer.Ordinal);
        foreach (var name in names.ToArray())
        {
            var parent = map.GetValueOrDefault(name)?.ParentName;
            while (parent is not null)
            {
                names.Add(parent);
                parent = map[parent].ParentName;
            }
        }

        // Editor counts refer only to the returned, authorized selection (not other groups).
        var groups = catalog.Where(g => names.Contains(g.Name)).Select(g =>
        {
            var subtree = SettingGroupHierarchy.SelectNames(catalog, g.Name, true);
            return new SettingGroupDto(
                g.Name,
                g.LocalizableDisplayName?.Localize(services) ?? g.DisplayName,
                g.LocalizableDescription?.Localize(services) ?? g.Description,
                allowed.Count(d => d.GroupName == g.Name))
            {
                ParentName = g.ParentName,
                TotalSettingCount = allowed.Count(d => d.GroupName is not null && subtree.Contains(d.GroupName))
            };
        }).ToList();

        return new(providerName, scope.Key, groups, items);
    }
}
