using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Common.Application;
using Ramsha.Localization.Abstractions;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Application service managing permission assignments, definitions, providers, and editor views.
/// </summary>
public class PermissionsService(
    IPermissionManager permissionManager,
    IPermissionDefinitionManager definitionManager,
    PermissionProviderResolversManager providerResolversManager,
    IServiceProvider? localizationServices) : RamshaService, IPermissionsService
{
    /// <summary>Retains the original constructor for existing callers and compiled integrations.</summary>
    public PermissionsService(
        IPermissionManager permissionManager,
        IPermissionDefinitionManager definitionManager,
        PermissionProviderResolversManager providerResolversManager)
        : this(permissionManager, definitionManager, providerResolversManager, null)
    {
    }

    private async Task<PermissionPolicySnapshot> PolicyAsync()
        => (localizationServices ?? ServiceProvider)?.GetService<IPermissionPolicyAccessor>() is { } policy
            ? await policy.GetAsync()
            : PermissionPolicySnapshot.Default;

    /// <inheritdoc />
    public async Task<IRamshaResult> AssignAsync(string permissionName, string providerName, string providerKey)
    {
        await Authorize(new(PermissionManagementOperation.UpdateAssignments, providerName, providerKey, [new(permissionName, true)]));
        ValidateScope(providerName, providerKey);
        return await permissionManager.AssignAsync(permissionName, providerName, providerKey);
    }

    /// <inheritdoc />
    public async Task<RamshaResult<List<PermissionInfo>>> GetAllAsync(string providerName, string providerKey)
    {
        await Authorize(new(PermissionManagementOperation.ReadAssignments, providerName, providerKey));
        ValidateScope(providerName, providerKey);
        return await permissionManager.GetAllAsync(providerName, providerKey);
    }

    /// <inheritdoc />
    public async Task<RamshaResult<PermissionInfo>> GetAsync(string permissionName, string providerName, string providerKey)
    {
        await Authorize(new(PermissionManagementOperation.ReadAssignments, providerName, providerKey));
        ValidateScope(providerName, providerKey);
        return await permissionManager.GetAsync(permissionName, providerName, providerKey);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PermissionDefinitionDto>> GetDefinitionsAsync(CancellationToken cancellationToken = default)
    {
        await Authorize(new(PermissionManagementOperation.ReadCatalog), cancellationToken);
        var defs = await definitionManager.GetPermissionsAsync();
        var groups = (await definitionManager.GetGroupsAsync()).ToDictionary(g => g.Name, StringComparer.Ordinal);
        // Resolve per response, not while building the singleton definition catalog.
        var services = localizationServices ?? ServiceProvider ?? NoLocalizationServices.Instance;
        string? Text(ILocalizableString? text, string? literal) => text?.Localize(services) ?? literal;
        var groupDescriptions = groups.ToDictionary(
            g => g.Key,
            g => Text(g.Value.LocalizableDescription, g.Value.Description),
            StringComparer.Ordinal);
        var groupNames = groups.ToDictionary(
            g => g.Key,
            g => Text(g.Value.LocalizableDisplayName, g.Value.DisplayName),
            StringComparer.Ordinal);
        // An empty definition list means unrestricted, not "no providers".
        // Expand only in the response; do not turn the cached definition into a
        // fixed allowlist or share its mutable list with API consumers.
        List<string>? allProviders = null;
        return defs.Select(x => new PermissionDefinitionDto(
            x.Name,
            x.GroupName,
            Text(x.LocalizableDescription, x.Description),
            x.Providers.Count > 0
                ? new List<string>(x.Providers)
                : new List<string>(allProviders ??= providerResolversManager.PermissionResolvers
                    .Select(provider => provider.GetProviderName()).Distinct(StringComparer.Ordinal).ToList()))
        {
            DisplayName = Text(x.LocalizableDisplayName, x.DisplayName),
            GroupDisplayName = groupNames.GetValueOrDefault(x.GroupName),
            GroupDescription = groupDescriptions.GetValueOrDefault(x.GroupName)
        })
        .ToList();
    }

    /// <inheritdoc />
    public async Task<IRamshaResult> UpdateAsync(UpdatePermissionsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var changes = request.Permissions?.ToArray();
        await Authorize(new(PermissionManagementOperation.UpdateAssignments, request.ProviderName, request.ProviderKey, changes), cancellationToken);
        ValidateScope(request.ProviderName, request.ProviderKey);
        return await permissionManager.UpdateAsync(request.ProviderName, request.ProviderKey, changes!, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IRamshaResult> RevokeAsync(string permissionName, string providerName, string providerKey)
    {
        await Authorize(new(PermissionManagementOperation.UpdateAssignments, providerName, providerKey, [new(permissionName, false)]));
        ValidateScope(providerName, providerKey);
        return await permissionManager.RevokeAsync(permissionName, providerName, providerKey);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PermissionProviderDto>> GetProvidersAsync(CancellationToken cancellationToken = default)
    {
        await Authorize(new(PermissionManagementOperation.ReadCatalog), cancellationToken);
        var definitions = await definitionManager.GetPermissionsAsync();
        var policy = await PolicyAsync();
        return providerResolversManager.PermissionResolvers.Select(p => p.GetProviderName()).Distinct(StringComparer.Ordinal)
            .Select(name => new PermissionProviderDto(
                name,
                definitions.Count(d => d.Providers.Count == 0 || d.Providers.Contains(name)))
            {
                IsManagementEnabled = policy.CanManage(name)
            }).ToList();
    }

    /// <inheritdoc />
    public async Task<PermissionEditorDto> GetEditorAsync(string providerName, string providerKey, CancellationToken cancellationToken = default)
    {
        await Authorize(new(PermissionManagementOperation.ReadAssignments, providerName, providerKey), cancellationToken);
        ValidateScope(providerName, providerKey);
        var groups = await definitionManager.GetGroupsAsync();
        var policy = await PolicyAsync();
        // Manager reads exact provider/key assignments in one query, not one query per permission.
        var direct = (await permissionManager.GetAllAsync(providerName, providerKey)).ToDictionary(p => p.Name, StringComparer.Ordinal);
        string? parentProvider = null, parentKey = null;
        if (providerName == PermissionProviderNames.RoleCompanyBranch &&
            ScopedPermissionKey.TryParseRoleCompanyBranch(providerKey, out var role, out var company, out _))
        {
            parentProvider = PermissionProviderNames.RoleCompany;
            parentKey = ScopedPermissionKey.BuildRoleCompany(role, company);
        }
        else if (providerName == PermissionProviderNames.UserCompanyBranch &&
            ScopedPermissionKey.TryParseUserCompanyBranch(providerKey, out var user, out company, out _))
        {
            parentProvider = PermissionProviderNames.UserCompany;
            parentKey = ScopedPermissionKey.BuildUserCompany(user, company);
        }

        var inherited = parentProvider is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : (await permissionManager.GetAllAsync(parentProvider, parentKey!))
                .Where(p => p.IsAssigned).Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        cancellationToken.ThrowIfCancellationRequested();
        var services = localizationServices ?? ServiceProvider ?? NoLocalizationServices.Instance;
        string? Text(ILocalizableString? value, string? literal) => value?.Localize(services) ?? literal;
        PermissionEditorItemDto Item(PermissionDefinition p)
        {
            var state = direct.GetValueOrDefault(p.Name);
            var allowed = p.Providers.Count == 0 || p.Providers.Contains(providerName);
            var inherits = parentProvider == PermissionProviderNames.RoleCompany ? policy.RoleCompanyInheritance : policy.UserCompanyInheritance;
            var baseline = parentProvider is not null && inherits && inherited.Contains(p.Name) &&
                (p.Providers.Count == 0 || p.Providers.Contains(parentProvider));
            var localState = parentProvider is null
                ? (PermissionOverrideState?)null
                : state?.OverrideState ?? (state?.IsAssigned == true ? PermissionOverrideState.Allow : PermissionOverrideState.Inherit);
            var effective = localState switch
            {
                PermissionOverrideState.Deny => false,
                PermissionOverrideState.Allow => allowed || baseline,
                PermissionOverrideState.Inherit => baseline,
                _ => state?.IsAssigned == true && allowed
            };
            return new(
                p.Name,
                Text(p.LocalizableDisplayName, p.DisplayName),
                Text(p.LocalizableDescription, p.Description),
                state?.IsAssigned == true,
                allowed,
                p.Children.Select(Item).ToList())
            {
                OverrideState = localState,
                IsInheritedGranted = baseline,
                IsEffectiveGranted = effective
            };
        }

        return new(
            providerName,
            providerKey,
            groups.Select(g => new PermissionEditorGroupDto(
                g.Name,
                Text(g.LocalizableDisplayName, g.DisplayName),
                Text(g.LocalizableDescription, g.Description),
                g.Permissions.Select(Item).ToList())).ToList())
        {
            Policy = policy
        };
    }

    private async Task Authorize(PermissionManagementResource resource, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var services = localizationServices ?? ServiceProvider;
        var access = services?.GetService<IPermissionManagementAuthorizer>();
        // A manually constructed service without an authorization dependency must never bypass management security.
        if (access is null)
        {
            throw new RamshaErrorException((RamshaResultStatus)403).WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.PermissionManagementAuthorizationIsNotConfigured);
        }

        await access.AuthorizeAsync(resource, cancellationToken);
    }

    private void ValidateScope(string providerName, string providerKey)
    {
        if (string.IsNullOrWhiteSpace(providerName) || string.IsNullOrWhiteSpace(providerKey) ||
            !providerResolversManager.PermissionResolvers.Any(p => p.GetProviderName() == providerName))
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.ARegisteredProviderAndNonEmptyProviderKeyAreRequired);
        }
    }

    // Metadata localization can fall back to keys; authorization above must still be configured.
    private sealed class NoLocalizationServices : IServiceProvider
    {
        public static readonly NoLocalizationServices Instance = new();
        public object? GetService(Type serviceType) => null;
    }
}
