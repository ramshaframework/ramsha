namespace Ramsha.Authorization;

/// <summary>
/// Default <see cref="IPermissionDefinitionContext"/> collecting groups and applying deferred
/// group and permission configuration callbacks.
/// </summary>
public class PermissionDefinitionContext : IPermissionDefinitionContext
{
    private readonly Dictionary<string, PermissionGroupDefinition> _groups = new(StringComparer.Ordinal);
    private readonly List<(string Name, Action<PermissionGroupBuilder> Configure)> _groupConfigurations = [];
    private readonly List<(string Name, Action<PermissionBuilder> Configure)> _permissionConfigurations = [];
    private bool _applying;
    private bool _completed;

    /// <summary>
    /// Gets the collected permission groups keyed by name.
    /// Kept for compatibility; configuration callbacks should use the supplied builders.
    /// </summary>
    public Dictionary<string, PermissionGroupDefinition> Groups => _groups;

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionDefinitionContext"/>.
    /// </summary>
    public PermissionDefinitionContext()
    {
    }

    /// <inheritdoc />
    public void Group(string name, Action<PermissionGroupBuilder> configure)
    {
        EnsureCollecting();
        if (_groups.ContainsKey(name))
        {
            throw new ArgumentException(
                $"Permission group '{name}' is already defined. Use ConfigureGroup to extend an existing group.",
                nameof(name));
        }

        var group = new PermissionGroupDefinition { Name = name };
        configure(new PermissionGroupBuilder(group));
        _groups.Add(name, group);
    }

    /// <inheritdoc />
    public void ConfigureGroup(string name, Action<PermissionGroupBuilder> configure)
    {
        EnsureCollecting();
        Validate(name, configure);
        _groupConfigurations.Add((name, configure));
    }

    /// <inheritdoc />
    public void ConfigurePermission(string name, Action<PermissionBuilder> configure)
    {
        EnsureCollecting();
        Validate(name, configure);
        _permissionConfigurations.Add((name, configure));
    }

    internal void ApplyConfigurations()
    {
        EnsureCollecting();
        _applying = true;
        try
        {
            foreach (var (name, configure) in _groupConfigurations)
            {
                if (!_groups.TryGetValue(name, out var group))
                {
                    throw new InvalidOperationException(
                        $"Cannot configure permission group '{name}': it was not defined by any provider.");
                }

                configure(new PermissionGroupBuilder(group));
            }

            // A callback may add children targeted by another callback. Resolve these
            // dependencies without requiring the target's provider to register first.
            var pending = _permissionConfigurations.ToList();
            var permissions = BuildPermissionIndex(_groups.Values);
            while (pending.Count > 0)
            {
                var progressed = false;
                for (var i = 0; i < pending.Count;)
                {
                    var (name, configure) = pending[i];
                    if (!permissions.TryGetValue(name, out var permission))
                    {
                        i++;
                        continue;
                    }

                    configure(new PermissionBuilder(permission));
                    pending.RemoveAt(i);
                    permissions = BuildPermissionIndex(_groups.Values);
                    progressed = true;
                }

                if (!progressed)
                {
                    throw new InvalidOperationException(
                        $"Cannot configure permission(s) {string.Join(", ", pending.Select(p => $"'{p.Name}'"))}: no definition was found after applying available configurations.");
                }
            }
        }
        finally
        {
            _completed = true;
            _applying = false;
        }
    }

    internal static Dictionary<string, PermissionDefinition> BuildPermissionIndex(
        IEnumerable<PermissionGroupDefinition> groups)
    {
        var permissions = new Dictionary<string, PermissionDefinition>(StringComparer.Ordinal);
        var visiting = new HashSet<PermissionDefinition>(ReferenceEqualityComparer.Instance);
        void Visit(PermissionDefinition permission)
        {
            if (!visiting.Add(permission))
            {
                throw new InvalidOperationException($"Cycle detected in permission definition '{permission.Name}'.");
            }

            if (!permissions.TryAdd(permission.Name, permission))
            {
                throw new InvalidOperationException(
                    $"Permission '{permission.Name}' is already defined. Use ConfigurePermission to customize an existing permission.");
            }

            foreach (var child in permission.Children)
            {
                Visit(child);
            }

            visiting.Remove(permission);
        }

        foreach (var group in groups)
        {
            foreach (var permission in group.Permissions)
            {
                Visit(permission);
            }
        }

        return permissions;
    }

    private static void Validate<T>(string name, Action<T> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(configure);
    }

    private void EnsureCollecting()
    {
        if (_applying || _completed)
        {
            throw new InvalidOperationException(
                "Permission configuration can only be registered during provider Define calls, before configurations are applied.");
        }
    }
}
