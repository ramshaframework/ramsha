

using Ramsha.Security;

namespace Ramsha.Authorization;

public class AuthorizationModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<SecurityModule>();
        context.DependsOn<Ramsha.Localization.Abstractions.LocalizationAbstractionsModule>();
    }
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
