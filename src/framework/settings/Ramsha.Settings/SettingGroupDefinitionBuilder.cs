using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

public class SettingGroupDefinitionBuilder
{
    private readonly SettingGroupDefinition _group;

    public SettingGroupDefinitionBuilder(SettingGroupDefinition group)
    {
        _group = group;
    }

    /// <summary>Name is globally unique and is not automatically prefixed by the parent's name.</summary>
    public SettingGroupDefinitionBuilder Group(string name, Action<SettingGroupDefinitionBuilder> configure)
    {
        var child = new SettingGroupDefinition(name) { ParentName = _group.Name };
        var builder = new SettingGroupDefinitionBuilder(child);
        configure(builder);
        _group.Children.Add(child);
        return builder;
    }

    public SettingGroupDefinitionBuilder DisplayName(string displayName)
    {
        _group.DisplayName = displayName;
        _group.LocalizableDisplayName = null;
        return this;
    }

    public SettingGroupDefinitionBuilder DisplayName(ILocalizableString displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        _group.LocalizableDisplayName = displayName;
        _group.DisplayName = null;
        return this;
    }

    public SettingGroupDefinitionBuilder Description(string description)
    {
        _group.Description = description;
        _group.LocalizableDescription = null;
        return this;
    }

    public SettingGroupDefinitionBuilder Description(ILocalizableString description)
    {
        ArgumentNullException.ThrowIfNull(description);
        _group.LocalizableDescription = description;
        _group.Description = null;
        return this;
    }

    public void Setting(SettingDefinition definition)
    {
        definition.GroupName = _group.Name;
        _group.SettingDefinitions.Add(definition);
    }

    public void Settings(params SettingDefinition[] definitions)
    {
        _group.SettingDefinitions.AddRange(definitions.Select(x =>
        {
            x.GroupName = _group.Name;
            return x;
        }).ToList());
    }

    public SettingGroupDefinitionBuilder Providers(string[] providers)
    {
        foreach (var setting in _group.SettingDefinitions.Where(x => x.Providers.Count == 0))
            setting.Providers = providers.ToList();

        return this;
    }

    public SettingDefinitionBuilder Setting<T>(string name, T? defaultValue = default)
    {
        var setting = new SettingDefinition(name, typeof(T), defaultValue, _group.Name);
        _group.SettingDefinitions.Add(setting);
        return new SettingDefinitionBuilder(setting);
    }
}
