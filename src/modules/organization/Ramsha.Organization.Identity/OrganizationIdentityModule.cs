using Ramsha.Identity.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;
using Ramsha.Organization.Application;
using Ramsha.Organization.Contracts;
namespace Ramsha.Organization.Identity;

/// <summary>Explicit opt-in: scoped R role keys replace JWT/global UserRole keys.
/// Existing Identity UserRole rows and keys are never rewritten. Guid Identity keys required.</summary>
public class OrganizationIdentityModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<OrganizationModule>().DependsOn<IdentityDomainModule>();
    public override void Prepare(PrepareContext context)
        => context.PrepareOptions<IMvcBuilder>(mvc => mvc.AddApplicationPart(typeof(OrganizationRoleAssignmentsController).Assembly));
    public override void BuildServices(BuildServicesContext context)
    {
        var types = context.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        if (types.GetIdentityIdOrBase() != typeof(Guid))
            throw new RamshaException("OrganizationIdentityModule requires Guid Identity keys. OrganizationModule itself has no Identity dependency.");
        var directory = typeof(IdentityOrganizationDirectory);
        context.Services.TryAddScoped(directory);
        context.Services.Replace(ServiceDescriptor.Scoped(typeof(IOrganizationRoleDirectory), sp => sp.GetRequiredService(directory)));
        // Preserve explicitly supplied application existence checks.
        var existing = context.Services.LastOrDefault(d => d.ServiceType == typeof(IUserExistenceChecker));
        if (existing is null || existing.ImplementationType == typeof(DefaultUserExistenceChecker))
        {
            if (existing is not null) context.Services.Remove(existing);
            context.Services.AddScoped(typeof(IUserExistenceChecker), sp => sp.GetRequiredService(directory));
        }
        context.Services.Replace(ServiceDescriptor.Scoped<IRolePermissionKeyProvider, OrganizationRolePermissionKeyProvider>());
        context.Services.TryAddTransient<IOrganizationRoleAssignmentService, OrganizationRoleAssignmentService>();
        context.Services.TryAddEnumerable(ServiceDescriptor.Scoped<IIdentityRoleDeletionHandler<Guid>, OrganizationRoleDeletionHandler>());
    }
}
public sealed class IdentityOrganizationDirectory(IIdentityDirectory<Guid> directory)
    : IOrganizationRoleDirectory, IUserExistenceChecker
{
    public async Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default)
        => userId != Guid.Empty && await directory.FindUserAsync(userId, cancellationToken) is not null;
    public async Task<bool> IsActiveUserAsync(Guid userId, CancellationToken cancellationToken = default)
        => userId != Guid.Empty && await directory.FindUserAsync(userId, cancellationToken) is { IsLockedOut: false };
    public async Task<OrganizationRoleInfo?> FindRoleAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        var role = roleId == Guid.Empty ? null : await directory.FindRoleByIdAsync(roleId, cancellationToken);
        return string.IsNullOrWhiteSpace(role?.Name) ? null : new(role.Id, role.Name);
    }
}
