using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;

namespace Ramsha.Account.Auth.WebAuth;

/// <summary>
/// MVC builder helpers for registering generic web authentication controllers.
/// </summary>
public static class MvcBuilderExtensions
{
    /// <summary>Adds the closed generic web <c>AccountController</c> using configured type replacements.</summary>
    public static void AddWebAuthGenericControllers(this IMvcBuilder builder)
    {
        var typesOptions = builder.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        builder.AddGenericControllers(
            typeof(AccountController<,,>).MakeGenericType(
                typesOptions.GetUserTypeOrBase(),
                typesOptions.GetIdentityIdOrBase(),
                typesOptions.GetOrSelf<RamshaLoginViewModel>()));
    }
}
