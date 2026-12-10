using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

public class SettingDefinition
{
    public string Name { get; set; }
    public string? GroupName { get; set; }
    public Type ValueType { get; set; }
    public string? DisplayName { get; set; }
    public ILocalizableString? LocalizableDisplayName { get; set; }
    public string? Description { get; set; }
    public ILocalizableString? LocalizableDescription { get; set; }
    public object? DefaultValue { get; set; }
    /// <summary>Explicitly safe to deliver to the browser. Registration alone never exposes a setting.</summary>
    public bool IsVisibleToClients { get; set; }
    public bool IsEncrypted { get; set; }
    /// <summary>Allows an authenticated user to manage only their own U override.</summary>
    public bool IsUserEditable { get; set; }
    /// <summary>Null for ordinary settings; explicit single/multi option metadata otherwise.</summary>
    public SettingOptionsDefinition? Options { get; set; }
    public List<string> Providers { get; set; } = [];


    internal SettingDefinition(string name, Type valueType, object? defaultValue = null, string? groupName = null)
    {
        Name = name;
        ValueType = valueType;
        DefaultValue = defaultValue;
        GroupName = groupName;
    }

    public static SettingDefinition Create<T>(string name, T? defaultValue = default)
        => new SettingDefinition(name, typeof(T), defaultValue);

}
