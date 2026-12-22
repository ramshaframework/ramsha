using Microsoft.Extensions.DependencyInjection;
using Ramsha.Identity.Application;
using Ramsha.Identity.Contracts;

namespace Ramsha.Identity;

/// <summary>
/// Builder for configuring identity service replacements during module preparation.
/// </summary>
public class RamshaIdentityBuilder
{
    /// <summary>Gets the underlying service collection.</summary>
    public IServiceCollection Services { get; }

    /// <summary>Initializes a new builder wrapping <paramref name="services"/>.</summary>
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
