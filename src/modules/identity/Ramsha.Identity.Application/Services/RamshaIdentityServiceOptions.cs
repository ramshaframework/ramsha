using Ramsha.Identity.Contracts;

namespace Ramsha.Identity.Application;

/// <summary>Prepared before service registration. DTO/key compatibility is checked
/// after all entity/DTO replacements have been applied, not when these methods run.</summary>
public sealed class RamshaIdentityServiceOptions
{
    public Type? UserServiceType { get; private set; }
    public Type? RoleServiceType { get; private set; }

    public RamshaIdentityServiceOptions ReplaceUserService<TService>()
        where TService : IRamshaIdentityUserServiceBase
    {
        UserServiceType = typeof(TService);
        return this;
    }

    public RamshaIdentityServiceOptions ReplaceRoleService<TService>()
        where TService : IRamshaIdentityRoleServiceBase
    {
        RoleServiceType = typeof(TService);
        return this;
    }
}
