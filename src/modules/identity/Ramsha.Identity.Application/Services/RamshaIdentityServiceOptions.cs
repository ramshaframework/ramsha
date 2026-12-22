using Ramsha.Identity.Contracts;

namespace Ramsha.Identity.Application;

/// <summary>Prepared before service registration. DTO/key compatibility is checked
/// after all entity/DTO replacements have been applied, not when these methods run.</summary>
public sealed class RamshaIdentityServiceOptions
{
    /// <summary>Gets the configured replacement user service type, if any.</summary>
    public Type? UserServiceType { get; private set; }

    /// <summary>Gets the configured replacement role service type, if any.</summary>
    public Type? RoleServiceType { get; private set; }

    /// <summary>Configures a replacement user application service type.</summary>
    public RamshaIdentityServiceOptions ReplaceUserService<TService>()
        where TService : IRamshaIdentityUserServiceBase
    {
        UserServiceType = typeof(TService);
        return this;
    }

    /// <summary>Configures a replacement role application service type.</summary>
    public RamshaIdentityServiceOptions ReplaceRoleService<TService>()
        where TService : IRamshaIdentityRoleServiceBase
    {
        RoleServiceType = typeof(TService);
        return this;
    }
}
