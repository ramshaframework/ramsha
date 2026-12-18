using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore;
using Ramsha.Organization.Domain;
namespace Ramsha.Organization.AspNetCore;
public class OrganizationAspNetCoreModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<OrganizationDomainModule>().DependsOn<AspNetCoreModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddSingleton<OrganizationHttpEnabled>();
        // Conventional discovery may already have registered this contributor.
        // Keep it exactly once and after the core contributor, whose authorization
        // entry must exist before we insert the organization middleware.
        foreach (var registration in context.Services.Where(d =>
            d.ServiceType == typeof(IRamshaPipelineContributor) &&
            d.ImplementationType == typeof(OrganizationPipelineContributor)).ToArray())
            context.Services.Remove(registration);
        context.Services.AddScoped<IRamshaPipelineContributor, OrganizationPipelineContributor>();
    }
}
public sealed class OrganizationHttpEnabled;
public sealed class OrganizationPipelineContributor : IRamshaPipelineContributor
{
    public void Configure(RamshaPipelineContext context)
    {
        if (context.GetService<OrganizationHttpEnabled>() is null) return;
        context.Pipeline.UseBefore(AspNetCorePipelineEntries.Authorization, "ramsha_organization_context",
            app => Microsoft.AspNetCore.Builder.UseMiddlewareExtensions.UseMiddleware<OrganizationContextMiddleware>(app));
    }
}
