using Ramsha.Localization.Abstractions;

namespace Ramsha.Authorization;

/// <summary>
/// Metadata describing a logical group of permissions.
/// </summary>
public class PermissionGroupDefinition
{
    /// <summary>
    /// Gets or sets the unique logical group name.
    /// </summary>
    public string Name { get; set; } = default!;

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
    /// Gets or sets the root permissions belonging to this group.
    /// </summary>
    public List<PermissionDefinition> Permissions { get; set; } = [];
}
