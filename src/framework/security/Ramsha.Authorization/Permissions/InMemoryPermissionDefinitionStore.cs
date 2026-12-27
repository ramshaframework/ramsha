using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ramsha.Authorization;

/// <summary>
/// Default thread-safe <see cref="IPermissionDefinitionStore"/> built lazily from registered
/// <see cref="IPermissionDefinitionProvider"/> implementations.
/// </summary>
public class InMemoryPermissionDefinitionStore : IPermissionDefinitionStore
{
    private readonly Lazy<Dictionary<string, PermissionGroupDefinition>> _lazyGroupDefinitions;
    private readonly Lazy<Dictionary<string, PermissionDefinition>> _lazyPermissionDefinitions;
    private readonly IServiceProvider _serviceProvider;
    private readonly RamshaPermissionOptions _options;

    private IDictionary<string, PermissionGroupDefinition> GroupDefinitions => _lazyGroupDefinitions.Value;
    private IDictionary<string, PermissionDefinition> PermissionsDefinitions => _lazyPermissionDefinitions.Value;

    /// <summary>
    /// Initializes a new instance of <see cref="InMemoryPermissionDefinitionStore"/>.
    /// </summary>
    /// <param name="serviceProvider">Root service provider used to create a scope for definition providers.</param>
    /// <param name="options">Configured permission options.</param>
    public InMemoryPermissionDefinitionStore(
        IServiceProvider serviceProvider,
        IOptions<RamshaPermissionOptions> options)
    {
        _options = options.Value;
        _serviceProvider = serviceProvider;
        _lazyGroupDefinitions = new(CreateGroups, true);
        _lazyPermissionDefinitions = new(CreatePermission, true);
    }

    private Dictionary<string, PermissionGroupDefinition> CreateGroups()
    {
        using var scope = _serviceProvider.CreateScope();
        var context = new PermissionDefinitionContext();

        var providers = _options.DefinitionProviders
            .Distinct()
            .Select(dp => scope.ServiceProvider.GetRequiredService(dp) as IPermissionDefinitionProvider)
            .ToList();

        foreach (var provider in providers)
        {
            provider?.Define(context);
        }

        context.ApplyConfigurations();
        return context.Groups;
    }

    private Dictionary<string, PermissionDefinition> CreatePermission()
    {
        return PermissionDefinitionContext.BuildPermissionIndex(GroupDefinitions.Values);
    }

    /// <inheritdoc />
    public Task<PermissionGroupDefinition?> GetGroupAsync(string groupName)
    {
        GroupDefinitions.TryGetValue(groupName, out var group);
        return Task.FromResult(group);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PermissionGroupDefinition>> GetGroupsAsync()
    {
        return Task.FromResult<IReadOnlyList<PermissionGroupDefinition>>(GroupDefinitions.Values.ToImmutableArray());
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PermissionDefinition>> GetPermissionsAsync()
    {
        return Task.FromResult<IReadOnlyList<PermissionDefinition>>(PermissionsDefinitions.Values.ToImmutableArray());
    }

    /// <inheritdoc />
    public Task<PermissionDefinition?> GetPermissionAsync(string name)
    {
        PermissionsDefinitions.TryGetValue(name, out var permission);
        return Task.FromResult(permission);
    }
}
