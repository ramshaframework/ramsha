using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

/// <summary>
/// Fluent builder for configuring a <see cref="SettingGroupDefinition"/>, its settings, and child groups.
/// </summary>
public class SettingGroupDefinitionBuilder
{
    private readonly SettingGroupDefinition _group;

    /// <summary>
    /// Initializes a new instance of <see cref="SettingGroupDefinitionBuilder"/>.
    /// </summary>
    /// <param name="group">The setting group definition to configure.</param>
    public SettingGroupDefinitionBuilder(SettingGroupDefinition group)
    {
        _group = group;
    }

    /// <summary>
    /// Defines a child group. <paramref name="name"/> is globally unique and is not automatically prefixed by the parent's name.
    /// </summary>
    /// <param name="name">The globally unique child group name.</param>
    /// <param name="configure">Callback that configures the child group.</param>
    /// <returns>The builder created for the child group.</returns>
    public SettingGroupDefinitionBuilder Group(string name, Action<SettingGroupDefinitionBuilder> configure)
    {
        var child = new SettingGroupDefinition(name) { ParentName = _group.Name };
        var builder = new SettingGroupDefinitionBuilder(child);
        configure(builder);
        _group.Children.Add(child);
        return builder;
    }

    /// <summary>
    /// Sets a plain-text display name, clearing any localizable display name.
    /// </summary>
    public SettingGroupDefinitionBuilder DisplayName(string displayName)
    {
        _group.DisplayName = displayName;
        _group.LocalizableDisplayName = null;
        return this;
    }

    /// <summary>
    /// Sets a deferred localizable display name, clearing any plain-text display name.
    /// </summary>
    public SettingGroupDefinitionBuilder DisplayName(ILocalizableString displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        _group.LocalizableDisplayName = displayName;
        _group.DisplayName = null;
        return this;
    }

    /// <summary>
    /// Sets a plain-text description, clearing any localizable description.
    /// </summary>
    public SettingGroupDefinitionBuilder Description(string description)
    {
        _group.Description = description;
        _group.LocalizableDescription = null;
        return this;
    }

    /// <summary>
    /// Sets a deferred localizable description, clearing any plain-text description.
    /// </summary>
    public SettingGroupDefinitionBuilder Description(ILocalizableString description)
    {
        ArgumentNullException.ThrowIfNull(description);
        _group.LocalizableDescription = description;
        _group.Description = null;
        return this;
    }

    /// <summary>
    /// Assigns a pre-built setting definition to this group.
    /// </summary>
    public void Setting(SettingDefinition definition)
    {
        definition.GroupName = _group.Name;
        _group.SettingDefinitions.Add(definition);
    }

    /// <summary>
    /// Assigns one or more pre-built setting definitions to this group.
    /// </summary>
    public void Settings(params SettingDefinition[] definitions)
    {
        _group.SettingDefinitions.AddRange(definitions.Select(x =>
        {
            x.GroupName = _group.Name;
            return x;
        }).ToList());
    }

    /// <summary>
    /// Applies default provider restrictions to all settings in this group that do not yet specify providers.
    /// </summary>
    public SettingGroupDefinitionBuilder Providers(string[] providers)
    {
        foreach (var setting in _group.SettingDefinitions.Where(x => x.Providers.Count == 0))
        {
            setting.Providers = providers.ToList();
        }

        return this;
    }

    /// <summary>
    /// Creates and adds a typed setting definition directly inside this group.
    /// </summary>
    public SettingDefinitionBuilder Setting<T>(string name, T? defaultValue = default)
    {
        var setting = new SettingDefinition(name, typeof(T), defaultValue, _group.Name);
        _group.SettingDefinitions.Add(setting);
        return new SettingDefinitionBuilder(setting);
    }
}
