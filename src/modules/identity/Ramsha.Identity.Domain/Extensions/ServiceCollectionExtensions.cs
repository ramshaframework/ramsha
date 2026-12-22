using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Common.Domain;
using Ramsha.Identity.Shared;
using Ramsha.Security.Claims;
using Ramsha.Settings;

namespace Ramsha.Identity.Domain;

/// <summary>
/// DI registration extensions for identity domain services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers identity managers, finders, policy providers, dynamic role claims contributor, and error describer.
    /// </summary>
    public static IServiceCollection AddRamshaIdentityDomainServices(this IServiceCollection services)
    {
        var typesOptions = services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();

        var entitiesTypes = typesOptions.GetRamshaIdentityEntitiesTypes();
        var keyType = typesOptions.GetIdentityIdOrBase();

        services.AddOptions<RamshaIdentityDynamicClaimsOptions>();
        var membershipReader = typeof(IdentityRoleMembershipReader<,>).MakeGenericType(entitiesTypes.UserType, keyType);
        services.TryAddScoped(typeof(IIdentityRoleMembershipReader<>).MakeGenericType(keyType), membershipReader);
        services.TryAddEnumerable(ServiceDescriptor.Scoped(
            typeof(IRamshaDynamicClaimsContributor),
            typeof(IdentityDynamicRoleClaimsContributor<>).MakeGenericType(keyType)));

        services.TryAddScoped<IIdentityPolicyProvider, IdentityPolicyProvider>();
        services.TryAddScoped<IdentityPolicyExecutor>();
        services.TryAddEnumerable(ServiceDescriptor.Transient<ISettingValueValidator, IdentitySettingValueValidator>());

        var userFinder = typeof(IdentityUserFinder<,,,,,>).MakeGenericType(
            entitiesTypes.UserType,
            keyType,
            entitiesTypes.UserRoleType,
            entitiesTypes.UserClaimType,
            entitiesTypes.UserLoginType,
            entitiesTypes.UserTokenType);
        var roleFinder = typeof(IdentityRoleFinder<,>).MakeGenericType(entitiesTypes.RoleType, keyType);
        // Replace only framework fallbacks; retain explicit consumer providers.
        foreach (var fallback in services.Where(d =>
            (d.ServiceType == typeof(IUserFinder<>).MakeGenericType(keyType) && d.ImplementationType == typeof(DefaultUserFinder<>).MakeGenericType(keyType)) ||
            (d.ServiceType == typeof(IRoleFinder<>).MakeGenericType(keyType) && d.ImplementationType == typeof(DefaultRoleFinder<>).MakeGenericType(keyType))).ToArray())
        {
            services.Remove(fallback);
        }

        if (!services.Any(d => d.ServiceType == typeof(IUserFinder<>) && d.ImplementationType != typeof(DefaultUserFinder<>)))
        {
            services.TryAddScoped(typeof(IUserFinder<>).MakeGenericType(keyType), userFinder);
        }

        if (!services.Any(d => d.ServiceType == typeof(IRoleFinder<>) && d.ImplementationType != typeof(DefaultRoleFinder<>)))
        {
            services.TryAddScoped(typeof(IRoleFinder<>).MakeGenericType(keyType), roleFinder);
        }

        // Replace only ASP.NET's default; preserve an explicit consumer describer.
        var describer = services.LastOrDefault(d => d.ServiceType == typeof(IdentityErrorDescriber));
        if (describer?.ImplementationType == typeof(IdentityErrorDescriber))
        {
            services.Remove(describer);
        }

        services.TryAddScoped<IdentityErrorDescriber, RamshaIdentityErrorDescriber>();

        // register userManager
        var ramshaUserManagerType = typeof(RamshaIdentityUserManager<,,,,,,,>).MakeGenericType(
            entitiesTypes.UserType,
            entitiesTypes.RoleType,
            keyType,
            entitiesTypes.UserRoleType,
            entitiesTypes.RoleClaimType,
            entitiesTypes.UserClaimType,
            entitiesTypes.UserLoginType,
            entitiesTypes.UserTokenType);

        services.TryAddScoped(ramshaUserManagerType);
        services.TryAddScoped(typeof(RamshaIdentityUserManager<>));
        services.TryAddScoped(typeof(RamshaIdentityUserManager<,>));

        var userManagerType = typeof(UserManager<>).MakeGenericType(entitiesTypes.UserType);
        // AddIdentityCore installs the plain manager before us. Replace only that
        // default; explicit application registrations remain authoritative.
        var defaultManager = services.LastOrDefault(d => d.ServiceType == userManagerType);
        if (defaultManager?.ImplementationType == userManagerType)
        {
            services.Remove(defaultManager);
        }

        services.TryAddScoped(userManagerType, provider => provider.GetRequiredService(ramshaUserManagerType));

        // register roleManager
        var ramshaRoleManagerType = typeof(RamshaIdentityRoleManager<,,,>).MakeGenericType(
            entitiesTypes.RoleType,
            keyType,
            entitiesTypes.UserRoleType,
            entitiesTypes.RoleClaimType);
        services.TryAddScoped(ramshaRoleManagerType);
        services.TryAddScoped(typeof(RamshaIdentityRoleManager<>));
        var roleManagerType = typeof(RoleManager<>).MakeGenericType(entitiesTypes.RoleType);
        var defaultRoleManager = services.LastOrDefault(d => d.ServiceType == roleManagerType);
        if (defaultRoleManager?.ImplementationType == roleManagerType)
        {
            services.Remove(defaultRoleManager);
        }

        services.TryAddScoped(roleManagerType, provider => provider.GetRequiredService(ramshaRoleManagerType));

        return services;
    }
}
