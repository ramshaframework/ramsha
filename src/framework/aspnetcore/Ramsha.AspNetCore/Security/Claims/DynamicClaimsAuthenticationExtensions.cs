using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.AspNetCore.Security.Claims;
using Ramsha.Security.Claims;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registration helpers for composing Ramsha's live dynamic claims transformation with host transformations.
/// </summary>
public static class DynamicClaimsAuthenticationExtensions
{
    private sealed class Registration
    {
        public ServiceDescriptor? Adapter { get; set; }
    }

    /// <summary>
    /// Called by AspNetCoreModule. If a host registers IClaimsTransformation later,
    /// call this again after that registration to compose the host transformation before live refresh.
    /// Existing transformation lifetime and disposal are preserved.
    /// </summary>
    public static IServiceCollection AddRamshaDynamicClaimsAuthentication(this IServiceCollection services)
    {
        var registration = services.FirstOrDefault(x => x.ServiceType == typeof(Registration))?.ImplementationInstance as Registration;
        var previous = services.LastOrDefault(x => x.ServiceType == typeof(IClaimsTransformation) && !x.IsKeyedService);
        if (registration?.Adapter is not null && ReferenceEquals(previous, registration.Adapter))
        {
            return services;
        }

        if (registration is null)
        {
            registration = new Registration();
            services.AddSingleton(registration);
        }
        else if (registration.Adapter is not null)
        {
            services.Remove(registration.Adapter);
        }

        services.AddHttpContextAccessor();
        services.TryAddScoped<IRamshaDynamicClaimsTransformer, RamshaDynamicClaimsTransformer>();
        var previousKey = new object();
        if (previous is not null)
        {
            services.Remove(previous);
            if (previous.ImplementationInstance is { } instance)
            {
                services.Add(ServiceDescriptor.KeyedSingleton(typeof(IClaimsTransformation), previousKey, instance));
            }
            else if (previous.ImplementationType is { } type)
            {
                services.Add(ServiceDescriptor.DescribeKeyed(typeof(IClaimsTransformation), previousKey, type, previous.Lifetime));
            }
            else
            {
                services.Add(ServiceDescriptor.DescribeKeyed(
                    typeof(IClaimsTransformation),
                    previousKey,
                    (sp, _) => previous.ImplementationFactory!(sp),
                    previous.Lifetime));
            }
        }

        var adapter = ServiceDescriptor.Scoped<IClaimsTransformation>(sp => new RamshaDynamicClaimsTransformation(
            sp.GetRequiredService<IRamshaDynamicClaimsTransformer>(),
            previous is null ? null : sp.GetRequiredKeyedService<IClaimsTransformation>(previousKey),
            sp.GetRequiredService<IHttpContextAccessor>()));
        services.Add(adapter);
        registration.Adapter = adapter;
        return services;
    }
}
