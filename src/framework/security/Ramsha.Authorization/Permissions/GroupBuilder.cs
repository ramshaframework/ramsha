using Ramsha.Localization.Abstractions;

namespace Ramsha.Authorization;

public class PermissionGroupBuilder
{
    private readonly PermissionGroupDefinition _group;

    public PermissionGroupBuilder(PermissionGroupDefinition group)
    {
        _group = group;
    }

    public PermissionGroupBuilder DisplayName(string displayName)
    {
        _group.DisplayName = displayName;
        _group.LocalizableDisplayName = null;
        return this;
    }

    public PermissionGroupBuilder DisplayName(ILocalizableString displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        _group.LocalizableDisplayName = displayName;
        _group.DisplayName = null;
        return this;
    }

    public PermissionGroupBuilder Description(string description)
    {
        _group.Description = description;
        _group.LocalizableDescription = null;
        return this;
    }

    public PermissionGroupBuilder Description(ILocalizableString description)
    {
        ArgumentNullException.ThrowIfNull(description);
        _group.LocalizableDescription = description;
        _group.Description = null;
        return this;
    }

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


