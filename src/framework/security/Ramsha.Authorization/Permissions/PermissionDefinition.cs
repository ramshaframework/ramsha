using Ramsha.Localization.Abstractions;

namespace Ramsha.Authorization;

/// <summary>
/// Metadata describing a single named permission, optional hierarchy children, and allowed providers.
/// </summary>
public class PermissionDefinition
{
    /// <summary>
    /// Gets or sets the unique logical name of the permission.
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
    /// Gets or sets the owning permission group name.
    /// </summary>
    public string GroupName { get; set; } = default!;

    /// <summary>
    /// Gets or sets an optional non-localized description.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets an optional deferred localizable description.
    /// </summary>
    public ILocalizableString? LocalizableDescription { get; set; }

    /// <summary>
    /// Gets or sets nested child permission definitions.
    /// </summary>
    public List<PermissionDefinition> Children { get; set; } = [];

    /// <summary>
    /// Gets or sets the optional allowlist of provider names that may evaluate this permission.
    /// </summary>
    public List<string> Providers { get; set; } = [];
}
