namespace Ramsha.Authorization;

public interface IPermissionDefinitionContext
{
    void Group(string name, Action<PermissionGroupBuilder> configure);

    /// <summary>Configure an existing group after all providers have defined their groups.</summary>
    void ConfigureGroup(string name, Action<PermissionGroupBuilder> configure)
        => throw new NotSupportedException("This definition context does not support group configuration.");

    /// <summary>Configure an existing permission, including nested children, after group configuration.</summary>
    void ConfigurePermission(string name, Action<PermissionBuilder> configure)
        => throw new NotSupportedException("This definition context does not support permission configuration.");
}


