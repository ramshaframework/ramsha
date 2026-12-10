using Microsoft.Extensions.DependencyInjection;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Persistence;
using Ramsha.Permissions.Domain;
namespace Ramsha.Permissions;
public sealed class PermissionsWorkspaceModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<PermissionsModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddPermissionWorkspaceServices();
        context.Services.AddRamshaDbContext<IPermissionWorkspaceDbContext, PermissionWorkspaceDbContext>(o =>
        {
            o.ReplaceDbContext<IPermissionsDbContext>();
            o.AddRepository<PermissionAuditLog, IPermissionAuditRepository, EFCorePermissionAuditRepository>();
        });
    }
}
