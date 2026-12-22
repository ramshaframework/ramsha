using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.AspNetCore;
using Ramsha.Identity.Domain;

namespace Ramsha.Identity.AspNetCore;

/// <summary>
/// ASP.NET Core module configuring identity cookies, token providers, and <see cref="RamshaSignInManager{TUser}"/>.
/// </summary>
public class IdentityAspNetCoreModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<IdentityDomainModule>()
            .DependsOn<AspNetCoreModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);

        context.PrepareOptions<RamshaIdentityOptions>(options =>
        {
            options.ConfigureIdentity(builder =>
            {
                builder.AddDefaultTokenProviders()
                    .AddSignInManager();
                var serviceType = typeof(SignInManager<>).MakeGenericType(builder.UserType);
                var registration = builder.Services.LastOrDefault(d => d.ServiceType == serviceType);
                if (registration?.ImplementationType == serviceType)
                {
                    builder.Services.Replace(ServiceDescriptor.Scoped(
                        serviceType,
                        typeof(RamshaSignInManager<>).MakeGenericType(builder.UserType)));
                }
            });
        });
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services
            .AddAuthentication(o =>
            {
                o.DefaultScheme = IdentityConstants.ApplicationScheme;
                o.DefaultSignInScheme = IdentityConstants.ApplicationScheme;
            }).AddIdentityCookies();
    }
}
