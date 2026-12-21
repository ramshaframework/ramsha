using Ramsha.Localization.Abstractions;

namespace Ramsha.Settings;

/// <summary>
/// Metadata describing a logical group of settings and optional hierarchical parent.
/// </summary>
public class SettingGroupDefinition
{
    /// <summary>
    /// Gets or sets the globally unique group name.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// Explicit parent identity; dots in <see cref="Name"/> do not imply hierarchy.
    /// </summary>
    public string? ParentName { get; set; }

    internal List<SettingGroupDefinition> Children { get; } = [];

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
    /// Gets or sets the settings belonging directly to this group.
    /// </summary>
    public List<SettingDefinition> SettingDefinitions { get; set; } = [];

    /// <summary>
    /// Initializes a new instance of <see cref="SettingGroupDefinition"/>.
    /// </summary>
    /// <param name="name">The globally unique group name.</param>
    public SettingGroupDefinition(string name)
    {
        Name = name;
    }

    /// <summary>
    /// Creates a new <see cref="SettingGroupDefinition"/> with the specified name.
    /// </summary>
    /// <param name="name">The globally unique group name.</param>
    public static SettingGroupDefinition Create(string name)
        => new(name);
}
