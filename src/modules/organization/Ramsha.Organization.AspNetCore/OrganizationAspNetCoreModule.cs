using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.AspNetCore;
using Ramsha.Organization.Domain;
namespace Ramsha.Organization.AspNetCore;
public class OrganizationAspNetCoreModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<OrganizationDomainModule>().DependsOn<AspNetCoreModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddSingleton<OrganizationHttpEnabled>();
        context.Services.TryAddEnumerable(ServiceDescriptor.Scoped<IRamshaPipelineContributor, OrganizationPipelineContributor>());
    }
}
public sealed class OrganizationHttpEnabled;
[ExplicitRegistration]
public sealed class OrganizationPipelineContributor : IRamshaPipelineContributor
{
    public void Configure(RamshaPipelineContext context)
    {
        if (context.GetService<OrganizationHttpEnabled>() is null) return;
        context.Pipeline.UseBefore(AspNetCorePipelineEntries.Authorization, "ramsha_organization_context",
            app => Microsoft.AspNetCore.Builder.UseMiddlewareExtensions.UseMiddleware<OrganizationContextMiddleware>(app));
    }
}
