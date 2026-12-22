using Ramsha.Permissions;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling the permissions module.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>Registers <see cref="PermissionsModule"/>.</summary>
    public static RamshaBuilder AddPermissions(this RamshaBuilder ramsha)
    {
        ramsha.AddModule<PermissionsModule>();
        return ramsha;
    }
}
