using Ramsha.Localization.Abstractions;

namespace Ramsha.Authorization;

public class PermissionBuilder
{
    private readonly PermissionDefinition _permission;

    public PermissionBuilder(PermissionDefinition permission)
    {
        _permission = permission;
    }

    public PermissionBuilder DisplayName(string displayName)
    {
        _permission.DisplayName = displayName;
        _permission.LocalizableDisplayName = null;
        return this;
    }

    public PermissionBuilder DisplayName(ILocalizableString displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        _permission.LocalizableDisplayName = displayName;
        _permission.DisplayName = null;
        return this;
    }

    public PermissionBuilder Description(string description)
    {
        _permission.Description = description;
        _permission.LocalizableDescription = null;
        return this;
    }

    public PermissionBuilder Description(ILocalizableString description)
    {
        ArgumentNullException.ThrowIfNull(description);
        _permission.LocalizableDescription = description;
        _permission.Description = null;
        return this;
    }

    public PermissionBuilder Children(Action<ChildPermissionBuilder> configure)
    {
        var builder = new ChildPermissionBuilder(_permission);
        configure(builder);
        return this;
    }

    public PermissionBuilder WithProviders(string[] providers)
    {
        foreach (var provider in providers)
        {
            _permission.Providers.Add(provider);
        }
        return this;
    }

}


