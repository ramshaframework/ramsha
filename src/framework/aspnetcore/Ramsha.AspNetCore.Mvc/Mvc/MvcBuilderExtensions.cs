using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Extension methods for registering generic MVC controllers on <see cref="IMvcBuilder"/>.
/// </summary>
public static class MvcBuilderExtensions
{
    /// <summary>
    /// Adds the specified controller types to the MVC application part feature providers.
    /// </summary>
    public static IMvcBuilder AddGenericControllers(this IMvcBuilder builder, params Type[] controllerType)
    {
        builder.ConfigureApplicationPartManager(c =>
        {
            c.FeatureProviders.Add(new GenericControllerFeatureProvider(controllerType.Select(x => x.GetTypeInfo()).ToArray()));
        });
        return builder;
    }
}
