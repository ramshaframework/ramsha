using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Caching.Redis;

/// <summary>
/// Ramsha module that configures StackExchange Redis as the distributed cache backing <see cref="CachingModule"/>.
/// </summary>
public class RedisCachingModule : RamshaModule
{
    /// <summary>
    /// Declares the dependency on <see cref="CachingModule"/>.
    /// </summary>
    /// <param name="context">The module registration context.</param>
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<CachingModule>();
    }

    /// <summary>
    /// Registers the StackExchange Redis distributed cache using the <c>Redis:Configuration</c>
    /// and <c>Redis:InstanceName</c> configuration keys.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = context.Configuration["Redis:Configuration"];
            options.InstanceName = context.Configuration["Redis:InstanceName"]
                ?? $"{Assembly.GetEntryAssembly()?.GetName().FullName}_";
        });
    }
}
