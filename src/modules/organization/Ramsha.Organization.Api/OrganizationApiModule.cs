using Ramsha.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Organization.Application;
using Ramsha.Organization.AspNetCore;
namespace Ramsha.Organization.Api;
public class OrganizationApiModule : RamshaModule
{
    public override void Prepare(PrepareContext context)
        => context.PrepareOptions<IMvcBuilder>(mvc => mvc.AddApplicationPart(typeof(CompaniesController).Assembly));
    public override void Register(RegisterContext context) => context.DependsOn<OrganizationApplicationModule>()
        .DependsOn<OrganizationAspNetCoreModule>().DependsOn<AspNetCoreMvcModule>();
}
