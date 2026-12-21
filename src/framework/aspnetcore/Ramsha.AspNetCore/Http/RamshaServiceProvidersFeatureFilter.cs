using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Features;

namespace Ramsha.AspNetCore;

/// <summary>
/// Startup filter that assigns a custom <see cref="IServiceProvidersFeature"/> to incoming requests.
/// </summary>
public class RamshaServiceProvidersFeatureFilter : IStartupFilter, IServiceProvidersFeature
{
    /// <summary>
    /// Initializes a new instance of <see cref="RamshaServiceProvidersFeatureFilter"/>.
    /// </summary>
    public RamshaServiceProvidersFeatureFilter(IServiceProvider serviceProvider)
    {
        RequestServices = serviceProvider;
    }

    /// <inheritdoc />
    public IServiceProvider RequestServices { get; set; }

    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(async (context, nxt) =>
            {
                context.Features.Set<IServiceProvidersFeature>(this);
                await nxt(context);
            });
            next(app);
        };
    }
}
