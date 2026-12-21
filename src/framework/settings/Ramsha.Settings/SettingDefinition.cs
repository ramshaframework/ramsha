using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

/// <summary>
/// Describes a single setting's identity, type, default value, visibility, encryption, and optional choices.
/// </summary>
public class SettingDefinition
{
    /// <summary>
    /// Gets or sets the unique logical name of the setting.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// Gets or sets the optional logical group name containing this setting.
    /// </summary>
    public string? GroupName { get; set; }

    /// <summary>
    /// Gets or sets the CLR type of the setting's value.
    /// </summary>
    public Type ValueType { get; set; }

    /// <summary>
    /// Gets or sets an optional non-localized display name.
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets an optional deferred localizable display name.
    /// </summary>
    public ILocalizableString? LocalizableDisplayName { get; set; }

    /// <summary>
    /// Gets or sets an optional non-localized description.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets an optional deferred localizable description.
    /// </summary>
    public ILocalizableString? LocalizableDescription { get; set; }

    /// <summary>
    /// Gets or sets the default value returned by the memory resolver when no override exists.
    /// </summary>
    public object? DefaultValue { get; set; }

    /// <summary>
    /// Explicitly safe to deliver to the browser. Registration alone never exposes a setting.
    /// </summary>
    public bool IsVisibleToClients { get; set; }

    /// <summary>
    /// Presentation only; never grants or denies settings access.
    /// </summary>
    public bool ShowInSettingsEditor { get; set; } = true;

    /// <summary>
    /// Optional client registry key. <see langword="null"/> preserves the default editor.
    /// Unknown keys must not fall back to an editable JSON/text field.
    /// </summary>
    public string? Editor { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether persisted values must be encrypted and never exposed publicly.
    /// </summary>
    public bool IsEncrypted { get; set; }

    /// <summary>
    /// Allows an authenticated user to manage only their own <c>U</c> override.
    /// </summary>
    public bool IsUserEditable { get; set; }

    /// <summary>
    /// <see langword="null"/> for ordinary settings; explicit single/multi option metadata otherwise.
    /// </summary>
    public SettingOptionsDefinition? Options { get; set; }

    /// <summary>
    /// Gets or sets the optional allowlist of provider names that may resolve or store this setting.
    /// </summary>
    public List<string> Providers { get; set; } = [];

    internal SettingDefinition(string name, Type valueType, object? defaultValue = null, string? groupName = null)
    {
        Name = name;
        ValueType = valueType;
        DefaultValue = defaultValue;
        GroupName = groupName;
    }

    /// <summary>
    /// Creates a new <see cref="SettingDefinition"/> typed as <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The setting value type.</typeparam>
    /// <param name="name">The unique logical setting name.</param>
    /// <param name="defaultValue">An optional default value.</param>
    public static SettingDefinition Create<T>(string name, T? defaultValue = default)
        => new(name, typeof(T), defaultValue);
}
