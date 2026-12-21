using Microsoft.Extensions.DependencyInjection;
using Ramsha.Account.Contracts;
using Ramsha.AspNetCore.Mvc;

namespace Ramsha.Account.Api;

/// <summary>
/// MVC builder helpers for registering generic account API controllers.
/// </summary>
public static class MvcBuilderExtensions
{
    /// <summary>Adds the closed generic <see cref="RamshaAccountController{TRegisterDto}"/> using configured type replacements.</summary>
    public static void AddAccountGenericControllers(this IMvcBuilder builder)
    {
        var typesOptions = builder.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        builder.AddGenericControllers(
            typeof(RamshaAccountController<>).MakeGenericType(typesOptions.GetOrSelf<RamshaRegisterDto>()));
    }
}
