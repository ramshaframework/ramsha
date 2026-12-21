using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ramsha.AspNetCore;

/// <summary>
/// Context passed to <see cref="IRamshaPipelineContributor"/> implementations during pipeline construction.
/// </summary>
public sealed class RamshaPipelineContext
{
    private readonly IServiceProvider _services;

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaPipelineContext"/>.
    /// </summary>
    public RamshaPipelineContext(IRamshaAppPipeline<IApplicationBuilder> pipeline, IServiceProvider services)
    {
        Pipeline = pipeline;
        _services = services;
    }

    /// <summary>Gets the pipeline builder receiving middleware entries.</summary>
    public IRamshaAppPipeline<IApplicationBuilder> Pipeline { get; }

    /// <summary>Resolves a required service from the contributor scope.</summary>
    public T GetRequiredService<T>()
        where T : notnull
        => _services.GetRequiredService<T>();

    /// <summary>Resolves an optional service from the contributor scope.</summary>
    public T? GetService<T>() => _services.GetService<T>();

    /// <summary>Gets the application <see cref="IConfiguration"/>.</summary>
    public IConfiguration GetConfiguration()
    {
        return GetRequiredService<IConfiguration>();
    }

    /// <summary>Gets strongly typed options of type <typeparamref name="T"/>.</summary>
    public IOptions<T> GetOptions<T>()
        where T : class
        => GetRequiredService<IOptions<T>>();
}
