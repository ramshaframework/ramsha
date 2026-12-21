using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Ramsha;
using Ramsha.AspNetCore;
using Ramsha.AspNetCore.Security.Claims;
using Ramsha.Files;
using Ramsha.Security.Claims;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Service registration helpers for Ramsha's ASP.NET Core integration.
/// </summary>
public static class AspNetCoreServiceCollectionExtension
{
    /// <summary>
    /// Registers ASP.NET Core services required by Ramsha including exception handling, dynamic claims,
    /// pipeline contributors, cookies, and request localization.
    /// </summary>
    public static IServiceCollection AddRamshaAspNetCoreService(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddOptions<RamshaRequestUnitOfWorkOptions>();
        services.AddRamshaDynamicClaimsAuthentication();
        services.AddSingleton<IPrincipalAccessor, HttpPrincipalAccessor>();
        services.TryAddSingleton<IRamshaAppPipeline<IApplicationBuilder>, RamshaAppPipeline<IApplicationBuilder>>();
        services.AddProblemDetails();
        services.AddExceptionHandler<RamshaGlobalExceptionHandler>();

        var pipelineContributorInterfaceType = typeof(IRamshaPipelineContributor);
        var contributors = RamshaTypeHelpers.GetRamshaTypes(pipelineContributorInterfaceType);
        foreach (var contributor in contributors)
        {
            services.AddScoped(pipelineContributorInterfaceType, contributor);
        }

        // The core pipeline is required even if the first assembly-discovery
        // snapshot was taken before this assembly was loaded.
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IRamshaPipelineContributor, AspNetCorePipelineContributor>());

        services.AddTransient<IRamshaCookieService, RamshaCookieService>();

        services.AddSingleton<IRamshaRequestLocalizationOptionsProvider, RamshaRequestLocalizationOptionsProvider>();

        services.PostConfigure<RamshaFilesOptions>(options =>
        {
            var env = services.GetRequiredService<IWebHostEnvironment>();
            options.PublicRootFilesPath ??= env.WebRootPath;
        });

        return services;
    }

    /// <summary>
    /// Returns the registered <see cref="IWebHostEnvironment"/> or a default development placeholder.
    /// </summary>
    public static IWebHostEnvironment GetHostingEnvironment(this IServiceCollection services)
    {
        var hostingEnvironment = services.GetSingletonInstanceOrNull<IWebHostEnvironment>();

        if (hostingEnvironment == null)
        {
            return new EmptyHostingEnvironment
            {
                EnvironmentName = Environments.Development
            };
        }

        return hostingEnvironment;
    }
}
