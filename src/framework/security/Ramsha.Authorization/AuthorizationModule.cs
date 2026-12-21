using Ramsha.Localization.Abstractions;
using Ramsha.Security;

namespace Ramsha.Authorization;

/// <summary>
/// Ramsha module that registers permission definitions, checking, resolvers, and ASP.NET Core authorization integration.
/// </summary>
public class AuthorizationModule : RamshaModule
{
    /// <summary>
    /// Declares dependencies on <see cref="SecurityModule"/> and <see cref="LocalizationAbstractionsModule"/>.
    /// </summary>
    /// <param name="context">The module registration context.</param>
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<SecurityModule>();
        context.DependsOn<LocalizationAbstractionsModule>();
    }

    /// <summary>
    /// Registers authorization services and adds the default user and role permission value resolvers.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.AddAuthorizationServices();

        context.Configure<RamshaPermissionOptions>(options =>
        {
            options.ValueResolvers.TryAdd<UserPermissionValueResolver>();
            options.ValueResolvers.TryAdd<RolePermissionValueResolver>();
        });
    }
}
