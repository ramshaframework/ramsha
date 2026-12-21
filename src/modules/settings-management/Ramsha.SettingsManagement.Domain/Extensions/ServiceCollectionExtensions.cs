using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Domain;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration helpers for settings management domain services and resolvers.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ISettingManager"/>, store adapters, and global/user resolvers.</summary>
    public static IServiceCollection AddSettingsManagementDomainServices(this IServiceCollection services)
    {
        services.AddRamshaDomainManager<ISettingManager, SettingManager>();

        services.TryAddTransient<ISettingOptionsService, SettingOptionsService>();
        services.AddTransient<ISettingManagerStore, SettingManagerStore>();
        services.AddTransient<GlobalSettingValueResolver>();
        services.AddTransient<UserSettingValueResolver>();
        services.Configure<RamshaSettingsOptions>(options =>
        {
            options.ValueResolvers.Insert(0, typeof(GlobalSettingValueResolver));
            options.ValueResolvers.Insert(0, typeof(UserSettingValueResolver));
        });
        services.Replace(ServiceDescriptor.Transient(typeof(ISettingStore), typeof(PersistSettingStore)));

        var settingManagerResolverInterfaceType = typeof(ISettingManagerResolver);

        var permissionResolvers = RamshaTypeHelpers.GetImplementationTypes<SettingsModule>(settingManagerResolverInterfaceType);
        foreach (var resolver in permissionResolvers)
        {
            services.AddTransient(settingManagerResolverInterfaceType, resolver);
            services.AddTransient(resolver);
        }

        services.Configure<SettingsManagementOptions>(options =>
        {
            options.ManagerResolvers.Add<UserSettingManagerResolver>();
            options.ManagerResolvers.Add<GlobalSettingManagerResolver>();
        });

        return services;
    }
}
