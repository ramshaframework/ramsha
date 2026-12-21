namespace Ramsha.Settings;

/// <summary>
/// Context passed to <see cref="ISettingDefinitionProvider.Define"/> for registering and configuring settings and groups.
/// </summary>
public interface ISettingDefinitionContext
{
    /// <summary>
    /// Adds one or more pre-built root setting definitions.
    /// </summary>
    /// <param name="definitions">The setting definitions to register.</param>
    void Settings(params SettingDefinition[] definitions);

    /// <summary>
    /// Adds a pre-built root setting definition.
    /// </summary>
    /// <param name="definitions">The setting definition to register.</param>
    void Setting(SettingDefinition definitions);

    /// <summary>
    /// Creates and registers a root setting definition with the specified name and optional default value.
    /// </summary>
    /// <typeparam name="T">The setting value type.</typeparam>
    /// <param name="name">The unique setting name.</param>
    /// <param name="defaultValue">An optional default value.</param>
    /// <returns>A fluent builder for configuring the setting.</returns>
    SettingDefinitionBuilder Setting<T>(string name, T? defaultValue = default);

    /// <summary>
    /// Defines a setting group and invokes <paramref name="configure"/> to populate its metadata, settings, and subgroups.
    /// </summary>
    /// <param name="name">The globally unique group name.</param>
    /// <param name="configure">Callback that configures the group.</param>
    /// <returns>The builder created for the group.</returns>
    SettingGroupDefinitionBuilder Group(string name, Action<SettingGroupDefinitionBuilder> configure);

    /// <summary>
    /// Returns a previously registered root setting definition by name, or <see langword="null"/>.
    /// </summary>
    /// <param name="name">The setting name.</param>
    SettingDefinition? GetRootSetting(string name);

    /// <summary>
    /// Returns a previously registered setting group definition by name, or <see langword="null"/>.
    /// </summary>
    /// <param name="name">The group name.</param>
    SettingGroupDefinition? GetGroup(string name);

    /// <summary>
    /// Configure an existing group after all providers have defined their settings.
    /// </summary>
    /// <param name="name">The existing group name.</param>
    /// <param name="configure">Callback that customizes the group.</param>
    void ConfigureGroup(string name, Action<SettingGroupDefinitionBuilder> configure)
        => throw new NotSupportedException("This setting definition context does not support group configuration.");

    /// <summary>
    /// Configure an existing root or grouped setting after group configurations.
    /// </summary>
    /// <param name="name">The existing setting name.</param>
    /// <param name="configure">Callback that customizes the setting.</param>
    void ConfigureSetting(string name, Action<SettingDefinitionBuilder> configure)
        => throw new NotSupportedException("This setting definition context does not support setting configuration.");
}
