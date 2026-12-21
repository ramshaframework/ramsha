using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ramsha.AspNetCore;

/// <summary>
/// Convenience extensions for accessing ASP.NET Core hosting services from <see cref="InitContext"/>.
/// </summary>
public static class AppInitContextExtensions
{
    /// <summary>Gets the application pipeline builder registered in DI.</summary>
    public static IRamshaAppPipeline<IApplicationBuilder> GetAppPipelineBuilder(this InitContext context)
    {
        return context.ServiceProvider.GetRequiredService<IRamshaAppPipeline<IApplicationBuilder>>();
    }

    /// <summary>Gets the current <see cref="IWebHostEnvironment"/>.</summary>
    public static IWebHostEnvironment GetEnvironment(this InitContext context)
    {
        return context.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
    }

    /// <summary>Gets the application <see cref="IConfiguration"/>.</summary>
    public static IConfiguration GetConfiguration(this InitContext context)
    {
        return context.ServiceProvider.GetRequiredService<IConfiguration>();
    }

    /// <summary>Gets strongly typed options of type <typeparamref name="T"/>.</summary>
    public static IOptions<T> GetOptions<T>(this InitContext context)
        where T : class
    {
        return context.ServiceProvider.GetRequiredService<IOptions<T>>();
    }
}
