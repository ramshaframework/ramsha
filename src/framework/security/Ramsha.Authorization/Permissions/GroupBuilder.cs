using Ramsha.Localization.Abstractions;

namespace Ramsha.Authorization;

/// <summary>
/// Fluent builder for configuring a <see cref="PermissionGroupDefinition"/> and its permissions.
/// </summary>
public class PermissionGroupBuilder
{
    private readonly PermissionGroupDefinition _group;

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionGroupBuilder"/>.
    /// </summary>
    /// <param name="group">The permission group definition to configure.</param>
    public PermissionGroupBuilder(PermissionGroupDefinition group)
    {
        _group = group;
    }

    /// <summary>
    /// Sets a plain-text display name, clearing any localizable display name.
    /// </summary>
    public PermissionGroupBuilder DisplayName(string displayName)
    {
        _group.DisplayName = displayName;
        _group.LocalizableDisplayName = null;
        return this;
    }

    /// <summary>
    /// Sets a deferred localizable display name, clearing any plain-text display name.
    /// </summary>
    public PermissionGroupBuilder DisplayName(ILocalizableString displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        _group.LocalizableDisplayName = displayName;
        _group.DisplayName = null;
        return this;
    }

    /// <summary>
    /// Sets a plain-text description, clearing any localizable description.
    /// </summary>
    public PermissionGroupBuilder Description(string description)
    {
        _group.Description = description;
        _group.LocalizableDescription = null;
        return this;
    }

    /// <summary>
    /// Sets a deferred localizable description, clearing any plain-text description.
    /// </summary>
    public PermissionGroupBuilder Description(ILocalizableString description)
    {
        ArgumentNullException.ThrowIfNull(description);
        _group.LocalizableDescription = description;
        _group.Description = null;
        return this;
    }

    /// <summary>
    /// Adds a new permission definition inside this group and returns a builder for configuring it.
    /// </summary>
    /// <param name="name">The unique permission name.</param>
    /// <param name="description">An optional description.</param>
    public PermissionBuilder Permission(string name, string? description = null)
    {
        var permission = new PermissionDefinition
        {
            Name = name,
            GroupName = _group.Name,
            Description = description
        };

        _group.Permissions.Add(permission);
        return new PermissionBuilder(permission);
    }
}
