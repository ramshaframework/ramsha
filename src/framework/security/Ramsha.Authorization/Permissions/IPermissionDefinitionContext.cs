namespace Ramsha.Authorization;

/// <summary>
/// Context passed to <see cref="IPermissionDefinitionProvider.Define"/> for registering and configuring permission groups.
/// </summary>
public interface IPermissionDefinitionContext
{
    /// <summary>
    /// Defines a new permission group and invokes <paramref name="configure"/> to populate it.
    /// </summary>
    /// <param name="name">The unique group name.</param>
    /// <param name="configure">Callback configuring the group.</param>
    void Group(string name, Action<PermissionGroupBuilder> configure);

    /// <summary>
    /// Configure an existing group after all providers have defined their groups.
    /// </summary>
    /// <param name="name">The existing group name.</param>
    /// <param name="configure">Callback customizing the group.</param>
    void ConfigureGroup(string name, Action<PermissionGroupBuilder> configure)
        => throw new NotSupportedException("This definition context does not support group configuration.");

    /// <summary>
    /// Configure an existing permission, including nested children, after group configuration.
    /// </summary>
    /// <param name="name">The existing permission name.</param>
    /// <param name="configure">Callback customizing the permission.</param>
    void ConfigurePermission(string name, Action<PermissionBuilder> configure)
        => throw new NotSupportedException("This definition context does not support permission configuration.");
}
