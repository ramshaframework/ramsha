namespace Ramsha.Settings;

/// <summary>
/// Default <see cref="ISettingDefinitionContext"/> that collects definitions and applies deferred
/// group and setting configuration callbacks after all providers have run.
/// </summary>
public class SettingDefinitionContext : ISettingDefinitionContext
{
    private readonly Dictionary<string, SettingDefinition> _rootSettingDefinitions = new();
    private readonly Dictionary<string, SettingGroupDefinition> _groupDefinitions = new();
    private readonly List<(string Name, Action<SettingGroupDefinitionBuilder> Configure)> _groupConfigurations = [];
    private readonly List<(string Name, Action<SettingDefinitionBuilder> Configure)> _settingConfigurations = [];
    private bool _applying;
    private bool _completed;

    /// <summary>
    /// Gets the collected root-level setting definitions keyed by name.
    /// </summary>
    public Dictionary<string, SettingDefinition> RootSetting => _rootSettingDefinitions;

    /// <summary>
    /// Gets the collected setting group definitions keyed by name.
    /// </summary>
    public Dictionary<string, SettingGroupDefinition> Groups => _groupDefinitions;

    /// <inheritdoc />
    public void Settings(params SettingDefinition[] definitions)
    {
        EnsureCollecting();
        foreach (var definition in definitions)
        {
            _rootSettingDefinitions.Add(definition.Name, definition);
        }
    }

    /// <inheritdoc />
    public SettingGroupDefinitionBuilder Group(string name, Action<SettingGroupDefinitionBuilder> configure)
    {
        EnsureCollecting();
        var group = SettingGroupDefinition.Create(name);

        var groupBuilder = new SettingGroupDefinitionBuilder(group);
        configure(groupBuilder);

        void Register(SettingGroupDefinition definition)
        {
            _groupDefinitions.Add(definition.Name, definition);
            foreach (var child in definition.Children)
            {
                Register(child);
            }
        }

        Register(group);
        return groupBuilder;
    }

    /// <inheritdoc />
    public SettingGroupDefinition? GetGroup(string name)
        => _groupDefinitions.TryGetValue(name, out var def) ? def : null;

    /// <inheritdoc />
    public void Setting(SettingDefinition definition)
    {
        EnsureCollecting();
        _rootSettingDefinitions.Add(definition.Name, definition);
    }

    /// <inheritdoc />
    public SettingDefinitionBuilder Setting<T>(string name, T? defaultValue = default)
    {
        EnsureCollecting();
        var setting = SettingDefinition.Create(name, defaultValue);
        _rootSettingDefinitions.Add(setting.Name, setting);
        return new SettingDefinitionBuilder(setting);
    }

    /// <inheritdoc />
    public SettingDefinition? GetRootSetting(string name)
        => _rootSettingDefinitions.TryGetValue(name, out var def) ? def : null;

    /// <inheritdoc />
    public void ConfigureGroup(string name, Action<SettingGroupDefinitionBuilder> configure)
    {
        EnsureCollecting();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(configure);
        _groupConfigurations.Add((name, configure));
    }

    /// <inheritdoc />
    public void ConfigureSetting(string name, Action<SettingDefinitionBuilder> configure)
    {
        EnsureCollecting();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(configure);
        _settingConfigurations.Add((name, configure));
    }

    internal void ApplyConfigurations()
    {
        EnsureCollecting();
        _applying = true;
        try
        {
            ReindexGroups();
            RegisterReferencedGroups();
            var pending = _groupConfigurations.ToList();
            while (pending.Count > 0)
            {
                var progressed = false;
                for (var i = 0; i < pending.Count;)
                {
                    var (name, configure) = pending[i];
                    if (!_groupDefinitions.TryGetValue(name, out var group))
                    {
                        i++;
                        continue;
                    }

                    configure(new SettingGroupDefinitionBuilder(group));
                    pending.RemoveAt(i);
                    ReindexGroups();
                    RegisterReferencedGroups();
                    progressed = true;
                }

                if (!progressed)
                {
                    throw new InvalidOperationException(
                        $"Cannot configure setting group(s) {string.Join(", ", pending.Select(p => $"'{p.Name}'"))}: no definition was found after applying available configurations.");
                }
            }

            // Index both root and grouped settings, including additions made above.
            // Never silently choose one definition when names collide.
            var definitions = new Dictionary<string, SettingDefinition>(StringComparer.Ordinal);
            foreach (var definition in AllSettings())
            {
                if (!definitions.TryAdd(definition.Name, definition))
                {
                    throw new InvalidOperationException(
                        $"Duplicate setting definition '{definition.Name}'. Use ConfigureSetting to customize an existing setting.");
                }
            }

            foreach (var (name, configure) in _settingConfigurations)
            {
                if (!definitions.TryGetValue(name, out var definition))
                {
                    throw new InvalidOperationException(
                        $"Cannot configure setting '{name}': it was not defined by any provider or group configuration.");
                }

                configure(new SettingDefinitionBuilder(definition));
            }
        }
        finally
        {
            _completed = true;
            _applying = false;
        }
    }

    private IEnumerable<SettingDefinition> AllSettings()
        => _rootSettingDefinitions.Values.Concat(_groupDefinitions.Values.SelectMany(g => g.SettingDefinitions));

    private void RegisterReferencedGroups()
    {
        // Preserve the legacy store's implicit groups for settings with GroupName,
        // and make them available to deferred group customization too.
        var names = AllSettings().Select(s => s.GroupName).Where(n => n is not null).ToArray();
        foreach (var name in names)
        {
            _groupDefinitions.TryAdd(name!, new SettingGroupDefinition(name!));
        }
    }

    private void ReindexGroups()
    {
        var index = new Dictionary<string, SettingGroupDefinition>(StringComparer.Ordinal);
        var visiting = new HashSet<SettingGroupDefinition>(ReferenceEqualityComparer.Instance);
        void Visit(SettingGroupDefinition group)
        {
            if (!visiting.Add(group))
            {
                throw new InvalidOperationException($"Setting group hierarchy contains a cycle at '{group.Name}'.");
            }

            if (index.TryGetValue(group.Name, out var existing))
            {
                if (!ReferenceEquals(existing, group))
                {
                    throw new InvalidOperationException(
                        $"Duplicate setting group '{group.Name}'. Use ConfigureGroup to customize an existing group.");
                }

                visiting.Remove(group);
                return; // Children are also present in the original flat dictionary.
            }

            index.Add(group.Name, group);
            foreach (var child in group.Children)
            {
                Visit(child);
            }

            visiting.Remove(group);
        }

        foreach (var group in _groupDefinitions.Values)
        {
            Visit(group);
        }

        _groupDefinitions.Clear();
        foreach (var pair in index)
        {
            _groupDefinitions.Add(pair.Key, pair.Value);
        }
    }

    private void EnsureCollecting()
    {
        if (_applying || _completed)
        {
            throw new InvalidOperationException(
                "Setting definitions and configurations can only be registered during provider Define calls; use the supplied builder inside configuration callbacks.");
        }
    }
}
