
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Application;
using Ramsha.Identity.Contracts;

namespace Ramsha.Identity;

public class RamshaIdentityBuilder
{
    public IServiceCollection Services { get; }

    public RamshaIdentityBuilder(IServiceCollection services)
    {
        Services = services;
    }
    /// <summary>Call during Prepare, before Identity application registration.</summary>
    public RamshaIdentityBuilder ReplaceUserService<TService>()
        where TService : IRamshaIdentityUserServiceBase
    {
        Services.PrepareOptions<RamshaIdentityServiceOptions>(o => o.ReplaceUserService<TService>());
        return this;
    }

    /// <summary>Call during Prepare, before Identity application registration.</summary>
    public RamshaIdentityBuilder ReplaceRoleService<TService>()
        where TService : IRamshaIdentityRoleServiceBase
    {
        Services.PrepareOptions<RamshaIdentityServiceOptions>(o => o.ReplaceRoleService<TService>());
        return this;
    }

}
