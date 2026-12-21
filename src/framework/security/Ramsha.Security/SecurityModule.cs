using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Security.Claims;
using Ramsha.Security.Users;

namespace Ramsha.Security;

/// <summary>
/// Ramsha module registering core principal access, claims transformation, and current-user services.
/// </summary>
public class SecurityModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
    }

    /// <summary>
    /// Registers <see cref="IPrincipalAccessor"/>, <see cref="IRamshaClaimsPrincipalFactory"/>,
    /// <see cref="IRamshaDynamicClaimsTransformer"/>, <see cref="ICurrentUser"/>, and discovered principal transformers.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.TryAddSingleton<IPrincipalAccessor, ThreadPrincipalAccessor>();
        context.Services.TryAddTransient<IRamshaClaimsPrincipalFactory, RamshaClaimsPrincipalFactory>();
        context.Services.TryAddScoped<IRamshaDynamicClaimsTransformer, RamshaDynamicClaimsTransformer>();
        context.Services.TryAddScoped<ICurrentUser, CurrentUser>();
        context.Services.AutoRegisterPrincipalTransformers();
    }
}
