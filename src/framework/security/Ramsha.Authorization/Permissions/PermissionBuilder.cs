using Ramsha.Localization.Abstractions;

namespace Ramsha.Authorization;

/// <summary>
/// Fluent builder for configuring metadata, child permissions, and provider restrictions on a <see cref="PermissionDefinition"/>.
/// </summary>
public class PermissionBuilder
{
    private readonly PermissionDefinition _permission;

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionBuilder"/>.
    /// </summary>
    /// <param name="permission">The permission definition to configure.</param>
    public PermissionBuilder(PermissionDefinition permission)
    {
        _permission = permission;
    }

    /// <summary>
    /// Sets a plain-text display name, clearing any localizable display name.
    /// </summary>
    public PermissionBuilder DisplayName(string displayName)
    {
        _permission.DisplayName = displayName;
        _permission.LocalizableDisplayName = null;
        return this;
    }

    /// <summary>
    /// Sets a deferred localizable display name, clearing any plain-text display name.
    /// </summary>
    public PermissionBuilder DisplayName(ILocalizableString displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        _permission.LocalizableDisplayName = displayName;
        _permission.DisplayName = null;
        return this;
    }

    /// <summary>
    /// Sets a plain-text description, clearing any localizable description.
    /// </summary>
    public PermissionBuilder Description(string description)
    {
        _permission.Description = description;
        _permission.LocalizableDescription = null;
        return this;
    }

    /// <summary>
    /// Sets a deferred localizable description, clearing any plain-text description.
    /// </summary>
    public PermissionBuilder Description(ILocalizableString description)
    {
        ArgumentNullException.ThrowIfNull(description);
        _permission.LocalizableDescription = description;
        _permission.Description = null;
        return this;
    }

    /// <summary>
    /// Configures child permissions nested under this permission definition.
    /// </summary>
    /// <param name="configure">Callback invoked with a <see cref="ChildPermissionBuilder"/>.</param>
    public PermissionBuilder Children(Action<ChildPermissionBuilder> configure)
    {
        var builder = new ChildPermissionBuilder(_permission);
        configure(builder);
        return this;
    }

    /// <summary>
    /// Restricts which permission value provider names are allowed to evaluate this permission.
    /// </summary>
    /// <param name="providers">The allowed provider names.</param>
    public PermissionBuilder WithProviders(string[] providers)
    {
        foreach (var provider in providers)
        {
            _permission.Providers.Add(provider);
        }

        return this;
    }
}
