using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// MVC builder helpers for registering generic JWT authentication controllers.
/// </summary>
public static class MvcBuilderExtensions
{
    /// <summary>Adds the closed generic JWT <c>AccountController</c> using configured type replacements.</summary>
    public static void AddJwtAuthGenericControllers(this IMvcBuilder builder)
    {
        var typesOptions = builder.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        builder.AddGenericControllers(
            typeof(AccountController<,,,,>).MakeGenericType(
                typesOptions.GetUserTypeOrBase(),
                typesOptions.GetIdentityIdOrBase(),
                typesOptions.GetOrSelf<RamshaJwtAuthenticateRequest>(),
                typesOptions.GetOrSelf<RamshaJwtRefreshRequest>(),
                typesOptions.GetOrSelf<RamshaJwtAuthResponse>()));
    }
}
