using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Shared;

namespace Ramsha.Identity.Application;

/// <summary>
/// DI registration extensions for identity application services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers identity user and role services, convenience aliases, and startup validation contributor.
    /// </summary>
    public static IServiceCollection AddRamshaIdentityApplicationServices(this IServiceCollection services)
    {
        var types = services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        var replacements = services.ExecutePreparedOptions<RamshaIdentityServiceOptions>();
        var user = IdentityServiceRegistration.Register(
            services,
            "User",
            types.GetBaseUserServiceType(),
            types.GetIdentityUserServiceOrBase(),
            replacements.UserServiceType,
            IdentityServiceKeys.User);
        var role = IdentityServiceRegistration.Register(
            services,
            "Role",
            types.GetBaseRoleServiceType(),
            types.GetIdentityRoleServiceOrBase(),
            replacements.RoleServiceType,
            IdentityServiceKeys.Role);

        // Non-generic aliases are meaningful only for the exact default public
        // DTO/Guid contract. They dispatch through that selected contract so old
        // replacements and custom DI bindings are not bypassed.
        if (user.Contract == typeof(IRamshaIdentityUserService<RamshaIdentityUserDto,
            CreateRamshaIdentityUserDto, UpdateRamshaIdentityUserDto, Guid>))
        {
            services.AddRamshaService(typeof(IdentityUserServiceAlias));
            services.TryAddTransient<IRamshaIdentityUserService>(p => p.GetRequiredService<IdentityUserServiceAlias>());
        }

        if (role.Contract == typeof(IRamshaIdentityRoleService<RamshaIdentityRoleDto,
            CreateRamshaIdentityRoleDto, UpdateRamshaIdentityRoleDto, Guid>))
        {
            services.AddRamshaService(typeof(IdentityRoleServiceAlias));
            services.TryAddTransient<IRamshaIdentityRoleService>(p => p.GetRequiredService<IdentityRoleServiceAlias>());
        }

        services.AddSingleton(new IdentityServiceBindings([user, role]));
        services.TryAddTransient<IdentityServiceValidationContributor>();
        services.Configure<RamshaHooksOptions>(options =>
            options.InitHookContributors.TryAdd<IdentityServiceValidationContributor>());
        return services;
    }
}
