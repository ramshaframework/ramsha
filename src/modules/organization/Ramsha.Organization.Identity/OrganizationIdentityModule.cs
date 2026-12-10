using Microsoft.AspNetCore.Identity;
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
        var entities = types.GetRamshaIdentityEntitiesTypes();
        var directory = typeof(IdentityOrganizationDirectory<,>).MakeGenericType(entities.UserType, entities.RoleType);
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
        context.Services.AddRamshaService<IOrganizationRoleAssignmentService, OrganizationRoleAssignmentService>();
    }
}
public sealed class IdentityOrganizationDirectory<TUser, TRole>(UserManager<TUser> users, RoleManager<TRole> roles)
    : IOrganizationRoleDirectory, IUserExistenceChecker where TUser : class where TRole : class
{
    public async Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default)
    { cancellationToken.ThrowIfCancellationRequested(); return userId != Guid.Empty && await users.FindByIdAsync(userId.ToString("D")) is not null; }
    public async Task<bool> IsActiveUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = userId == Guid.Empty ? null : await users.FindByIdAsync(userId.ToString("D"));
        return user is not null && (!users.SupportsUserLockout || !await users.IsLockedOutAsync(user));
    }
    public async Task<OrganizationRoleInfo?> FindRoleAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var role = roleId == Guid.Empty ? null : await roles.FindByIdAsync(roleId.ToString("D"));
        if (role is null) return null;
        var name = await roles.GetRoleNameAsync(role);
        return string.IsNullOrWhiteSpace(name) ? null : new(roleId, name);
    }
}
