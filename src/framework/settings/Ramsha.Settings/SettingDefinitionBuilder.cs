using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

public class SettingDefinitionBuilder
{
    private readonly SettingDefinition _setting;

    public SettingDefinitionBuilder(SettingDefinition setting)
    {
        _setting = setting;
    }

    public SettingDefinitionBuilder DisplayName(string displayName)
    {
        _setting.DisplayName = displayName;
        _setting.LocalizableDisplayName = null;
        return this;
    }

    public SettingDefinitionBuilder ExposeToClient(bool expose = true)
    {
        _setting.IsVisibleToClients = expose;
        return this;
    }
    public SettingDefinitionBuilder ShowInSettingsEditor(bool show = true)
    {
        _setting.ShowInSettingsEditor = show;
        return this;
    }

    public SettingDefinitionBuilder Editor(string? editor)
    {
        if (editor is not null && (string.IsNullOrWhiteSpace(editor) || editor.Length > 128))
            throw new ArgumentException("Editor must be a non-empty registry key of at most 128 characters.", nameof(editor));
        _setting.Editor = editor;
        return this;
    }

    public SettingDefinitionBuilder Encrypt(bool encrypt = true)
    {
        _setting.IsEncrypted = encrypt;
        return this;
    }
    public SettingDefinitionBuilder UserEditable(bool editable = true)
    {
        _setting.IsUserEditable = editable;
        return this;
    }

    public SettingDefinitionBuilder DisplayName(ILocalizableString displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        _setting.LocalizableDisplayName = displayName;
        _setting.DisplayName = null;
        return this;
    }

    public SettingDefinitionBuilder Description(string description)
    {
        _setting.Description = description;
        _setting.LocalizableDescription = null;
        return this;
    }

    public SettingDefinitionBuilder Description(ILocalizableString description)
    {
        ArgumentNullException.ThrowIfNull(description);
        _setting.LocalizableDescription = description;
        _setting.Description = null;
        return this;
    }

    public SettingDefinitionBuilder SingleOption(Action<SettingOptionsBuilder> configure)
        => ConfigureOptions(SettingSelectionMode.Single, configure);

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

    public SettingDefinitionBuilder Providers(string[] providers)
    {
        _setting.Providers = providers.ToList();
        return this;
    }

}
