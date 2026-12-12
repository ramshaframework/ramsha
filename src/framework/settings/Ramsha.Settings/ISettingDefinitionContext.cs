namespace Ramsha.Settings;

public interface ISettingDefinitionContext
{
    void Settings(params SettingDefinition[] definitions);
    void Setting(SettingDefinition definitions);
    SettingDefinitionBuilder Setting<T>(string name, T? defaultValue = default);
    SettingGroupDefinitionBuilder Group(string name, Action<SettingGroupDefinitionBuilder> configure);
    SettingDefinition? GetRootSetting(string name);
    SettingGroupDefinition? GetGroup(string name);

    /// <summary>Configure an existing group after all providers have defined their settings.</summary>
    void ConfigureGroup(string name, Action<SettingGroupDefinitionBuilder> configure)
        => throw new NotSupportedException("This setting definition context does not support group configuration.");

    /// <summary>Configure an existing root or grouped setting after group configurations.</summary>
    void ConfigureSetting(string name, Action<SettingDefinitionBuilder> configure)
        => throw new NotSupportedException("This setting definition context does not support setting configuration.");

}
