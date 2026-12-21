using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

/// <summary>
/// Fluent builder for configuring metadata, visibility, encryption, providers, and options on a <see cref="SettingDefinition"/>.
/// </summary>
public class SettingDefinitionBuilder
{
    private readonly SettingDefinition _setting;

    /// <summary>
    /// Initializes a new instance of <see cref="SettingDefinitionBuilder"/>.
    /// </summary>
    /// <param name="setting">The setting definition to configure.</param>
    public SettingDefinitionBuilder(SettingDefinition setting)
    {
        _setting = setting;
    }

    /// <summary>
    /// Sets a plain-text display name, clearing any previously assigned localizable display name.
    /// </summary>
    public SettingDefinitionBuilder DisplayName(string displayName)
    {
        _setting.DisplayName = displayName;
        _setting.LocalizableDisplayName = null;
        return this;
    }

    /// <summary>
    /// Controls whether the setting may be exposed to client/browser configuration payloads.
    /// </summary>
    public SettingDefinitionBuilder ExposeToClient(bool expose = true)
    {
        _setting.IsVisibleToClients = expose;
        return this;
    }

    /// <summary>
    /// Controls whether the setting is displayed in the settings management editor UI.
    /// </summary>
    public SettingDefinitionBuilder ShowInSettingsEditor(bool show = true)
    {
        _setting.ShowInSettingsEditor = show;
        return this;
    }

    /// <summary>
    /// Assigns an optional client editor registry key (up to 128 characters).
    /// </summary>
    public SettingDefinitionBuilder Editor(string? editor)
    {
        if (editor is not null && (string.IsNullOrWhiteSpace(editor) || editor.Length > 128))
        {
            throw new ArgumentException("Editor must be a non-empty registry key of at most 128 characters.", nameof(editor));
        }

        _setting.Editor = editor;
        return this;
    }

    /// <summary>
    /// Marks the setting as encrypted (cannot be public, user-editable, or have a plaintext default).
    /// </summary>
    public SettingDefinitionBuilder Encrypt(bool encrypt = true)
    {
        _setting.IsEncrypted = encrypt;
        return this;
    }

    /// <summary>
    /// Marks whether authenticated users may manage their own user-scoped override.
    /// </summary>
    public SettingDefinitionBuilder UserEditable(bool editable = true)
    {
        _setting.IsUserEditable = editable;
        return this;
    }

    /// <summary>
    /// Sets a deferred localizable display name, clearing any plain-text display name.
    /// </summary>
    public SettingDefinitionBuilder DisplayName(ILocalizableString displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        _setting.LocalizableDisplayName = displayName;
        _setting.DisplayName = null;
        return this;
    }

    /// <summary>
    /// Sets a plain-text description, clearing any localizable description.
    /// </summary>
    public SettingDefinitionBuilder Description(string description)
    {
        _setting.Description = description;
        _setting.LocalizableDescription = null;
        return this;
    }

    /// <summary>
    /// Sets a deferred localizable description, clearing any plain-text description.
    /// </summary>
    public SettingDefinitionBuilder Description(ILocalizableString description)
    {
        ArgumentNullException.ThrowIfNull(description);
        _setting.LocalizableDescription = description;
        _setting.Description = null;
        return this;
    }

    /// <summary>
    /// Configures selectable single-choice options for this setting.
    /// </summary>
    public SettingDefinitionBuilder SingleOption(Action<SettingOptionsBuilder> configure)
        => ConfigureOptions(SettingSelectionMode.Single, configure);

    /// <summary>
    /// Configures selectable multi-choice options for this setting.
    /// </summary>
    public SettingDefinitionBuilder MultiOption(Action<SettingOptionsBuilder> configure)
        => ConfigureOptions(SettingSelectionMode.Multi, configure);

    private SettingDefinitionBuilder ConfigureOptions(SettingSelectionMode mode, Action<SettingOptionsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _setting.Options = new SettingOptionsDefinition { SelectionMode = mode };
        configure(new SettingOptionsBuilder(_setting, _setting.Options));
        SettingOptionRules.ValidateDefinition(_setting);
        return this;
    }

    /// <summary>
    /// Restricts which value providers may resolve or store overrides for this setting.
    /// </summary>
    public SettingDefinitionBuilder Providers(string[] providers)
    {
        _setting.Providers = providers.ToList();
        return this;
    }
}
