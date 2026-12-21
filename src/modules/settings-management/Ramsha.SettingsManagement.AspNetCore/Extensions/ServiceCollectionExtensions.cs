using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.SettingsManagement.AspNetCore;
using Ramsha.SettingsManagement.Domain;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration helpers for ASP.NET Core settings management adapters.
/// </summary>
public static class SettingsManagementAspNetCoreServiceCollectionExtensions
{
    /// <summary>Registers Data Protection and the default <see cref="ISettingValueProtector"/> implementation.</summary>
    public static IServiceCollection AddSettingsManagementAspNetCoreServices(this IServiceCollection services)
    {
        services.AddDataProtection();
        services.TryAddSingleton<ISettingValueProtector, SettingValueProtector>();
        return services;
    }
}
