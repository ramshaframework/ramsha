using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Shared;

namespace Ramsha.Identity.Api;

/// <summary>
/// MVC builder extensions for registering generic identity API controllers.
/// </summary>
public static class MvcBuilderExtensions
{
    /// <summary>Adds generic user and role controllers closed over configured DTO and key types.</summary>
    public static void AddIdentityGenericControllers(this IMvcBuilder builder)
    {
        var typesOptions = builder.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        var keyType = typesOptions.GetIdentityIdOrBase();

        builder.AddGenericControllers(
            typeof(RamshaIdentityRoleController<,,,>).MakeGenericType(
                typesOptions.GetOrSelf<RamshaIdentityRoleDto>(),
                typesOptions.GetOrSelf<CreateRamshaIdentityRoleDto>(),
                typesOptions.GetOrSelf<UpdateRamshaIdentityRoleDto>(),
                keyType),
            typeof(RamshaIdentityUserController<,,,>).MakeGenericType(
                typesOptions.GetOrSelf<RamshaIdentityUserDto>(),
                typesOptions.GetOrSelf<CreateRamshaIdentityUserDto>(),
                typesOptions.GetOrSelf<UpdateRamshaIdentityUserDto>(),
                keyType));
    }
}
