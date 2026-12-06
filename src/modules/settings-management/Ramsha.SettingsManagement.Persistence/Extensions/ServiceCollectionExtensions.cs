

using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Persistence;

namespace Microsoft.Extensions.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSettingsManagementPersistenceServices(this IServiceCollection services)
    {
        services.AddDataProtection();
        services.TryAddSingleton<ISettingValueProtector, SettingValueProtector>();
        services.AddRamshaDbContext<ISettingsManagementDbContext, SettingsManagementDbContext>(options =>
        {
            options.AddRepository<Setting, ISettingRepository, EFSettingRepository>();
        });
        return services;
    }
}
