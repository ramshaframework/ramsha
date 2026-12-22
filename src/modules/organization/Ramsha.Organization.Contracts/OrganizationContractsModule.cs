using Microsoft.Extensions.DependencyInjection;
using Ramsha.Authorization;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Contracts;

/// <summary>
/// Contracts module registering organization DTOs, service interfaces, and permission definitions.
/// </summary>
public class OrganizationContractsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<OrganizationSharedModule>().DependsOn<AuthorizationModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddTransient<OrganizationPermissionDefinitionProvider>();
        context.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<OrganizationPermissionDefinitionProvider>());
    }
}
