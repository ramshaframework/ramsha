using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;

namespace Ramsha.Account.Auth.ApiAuth;

/// <summary>
/// MVC builder helpers for registering generic API authentication controllers.
/// </summary>
public static class MvcBuilderExtensions
{
    /// <summary>Adds the closed generic <see cref="AccountController{TUser, TId, TLoginRequest, TLoginResponse}"/>.</summary>
    public static void AddAccountApiAuthGenericControllers(this IMvcBuilder builder)
    {
        var typesOptions = builder.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        builder.AddGenericControllers(
            typeof(AccountController<,,,>).MakeGenericType(
                typesOptions.GetUserTypeOrBase(),
                typesOptions.GetIdentityIdOrBase(),
                typesOptions.GetOrSelf<RamshaLoginRequest>(),
                typesOptions.GetOrSelf<RamshaLoginResponse>()));
    }
}
