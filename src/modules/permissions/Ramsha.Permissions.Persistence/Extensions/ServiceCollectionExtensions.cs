using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Persistence;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration extensions for permissions persistence services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="PermissionsDbContext"/> and default EF Core permission repositories.</summary>
    public static IServiceCollection AddPermissionsPersistenceServices(this IServiceCollection services)
    {
        services.AddRamshaDbContext<IPermissionsDbContext, PermissionsDbContext>(options =>
        {
            options.AddRepository<Permission, IPermissionRepository, EFCorePermissionRepository>();
            options.AddRepository<PermissionAuditLog, IPermissionAuditRepository, EFCorePermissionAuditRepository>();
        });

        return services;
    }
}
