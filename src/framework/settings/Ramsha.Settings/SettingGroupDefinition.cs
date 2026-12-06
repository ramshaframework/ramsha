using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

public class SettingGroupDefinition
{
    public string Name { get; set; }
    /// <summary>Explicit parent identity; dots in Name do not imply hierarchy.</summary>
    public string? ParentName { get; set; }
    internal List<SettingGroupDefinition> Children { get; } = [];
    public string? DisplayName { get; set; }
    public ILocalizableString? LocalizableDisplayName { get; set; }
    public string? Description { get; set; }
    public ILocalizableString? LocalizableDescription { get; set; }
    public List<SettingDefinition> SettingDefinitions { get; set; } = [];

    public SettingGroupDefinition(string name)
    {
        Name = name;
    }

    public static SettingGroupDefinition Create(string name)
        => new SettingGroupDefinition(name);

}
