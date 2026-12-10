using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Identity.Shared;
using Ramsha.Settings;

namespace Ramsha.Identity.Domain;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRamshaIdentityDomainServices(this IServiceCollection services)
    {
        var typesOptions = services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();

        var entitiesTypes = typesOptions.GetRamshaIdentityEntitiesTypes();
        var keyType = typesOptions.GetIdentityIdOrBase();

        services.TryAddScoped<IIdentityPolicyProvider, IdentityPolicyProvider>();
        services.TryAddScoped<IdentityPolicyExecutor>();
        services.TryAddEnumerable(ServiceDescriptor.Transient<ISettingValueValidator, IdentitySettingValueValidator>());

        // register userManager
        var ramshaUserManagerType = typeof(RamshaIdentityUserManager<,,,,,,,>).MakeGenericType(entitiesTypes.UserType, entitiesTypes.RoleType, keyType, entitiesTypes.UserRoleType, entitiesTypes.RoleClaimType, entitiesTypes.UserClaimType, entitiesTypes.UserLoginType, entitiesTypes.UserTokenType);

        services.TryAddScoped(ramshaUserManagerType);
        services.TryAddScoped(typeof(RamshaIdentityUserManager<>));
        services.TryAddScoped(typeof(RamshaIdentityUserManager<,>));

        var userManagerType = typeof(UserManager<>).MakeGenericType(entitiesTypes.UserType);
        // AddIdentityCore installs the plain manager before us. Replace only that
        // default; explicit application registrations remain authoritative.
        var defaultManager = services.LastOrDefault(d => d.ServiceType == userManagerType);
        if (defaultManager?.ImplementationType == userManagerType) services.Remove(defaultManager);
        services.TryAddScoped(userManagerType, provider => provider.GetRequiredService(ramshaUserManagerType));

        // register roleManager
        var ramshaRoleManagerType = typeof(RamshaIdentityRoleManager<,,,>).MakeGenericType(entitiesTypes.RoleType, keyType, entitiesTypes.UserRoleType, entitiesTypes.RoleClaimType);
        services.TryAddScoped(ramshaRoleManagerType);
        services.TryAddScoped(typeof(RamshaIdentityRoleManager<>));
        services.TryAddScoped(typeof(RoleManager<>).MakeGenericType(entitiesTypes.RoleType), provider => provider.GetService(ramshaRoleManagerType));

        return services;

    }
}
