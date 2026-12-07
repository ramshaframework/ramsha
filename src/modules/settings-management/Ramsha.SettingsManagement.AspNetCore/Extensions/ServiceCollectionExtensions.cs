using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.SettingsManagement.AspNetCore;
using Ramsha.SettingsManagement.Domain;

namespace Microsoft.Extensions.DependencyInjection;

public static class SettingsManagementAspNetCoreServiceCollectionExtensions
{
    public static IServiceCollection AddSettingsManagementAspNetCoreServices(this IServiceCollection services)
    {
        services.AddDataProtection();
        services.TryAddSingleton<ISettingValueProtector, SettingValueProtector>();
        return services;
    }
}
