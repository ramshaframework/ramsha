using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.Contracts;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration helpers for settings management application services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ISettingsService"/>, authorizer, and target discovery service.</summary>
    public static IServiceCollection AddSettingsManagementApplicationServices(this IServiceCollection services)
    {
        services.AddRamshaService<ISettingsService, SettingsService>();
        services.TryAddTransient<ISettingManagementAuthorizer, SettingManagementAuthorizer>();
        services.TryAddScoped<ISettingManagementTargetService, SettingManagementTargetService>();
        return services;
    }
}
