using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Persistence;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration helpers for settings management persistence services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="SettingsManagementDbContext"/> and <see cref="EFSettingRepository"/>.</summary>
    public static IServiceCollection AddSettingsManagementPersistenceServices(this IServiceCollection services)
    {
        services.AddRamshaDbContext<ISettingsManagementDbContext, SettingsManagementDbContext>(options =>
        {
            options.AddRepository<Setting, ISettingRepository, EFSettingRepository>();
        });
        return services;
    }
}
