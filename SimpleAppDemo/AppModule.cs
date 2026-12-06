using Ramsha;
using Ramsha.Authorization;
using Ramsha.EntityFrameworkCore.PostgreSql;
using Ramsha.Identity;
using Ramsha.Localization.Abstractions;
using SimpleAppDemo.Resources;

public class AppModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<IdentityModule>();
        context.DependsOn<EntityFrameworkCorePostgreSqlModule>();
    }

    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddRamshaDbContext<AppDbContext>();


    }
}


public class PermissionDef : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        context.Group("products", g =>
        {
            g.DisplayName(LocalizableString.Create<AppResource>("Permissions:ProductsGroup"))
                .Description(LocalizableString.Create<AppResource>("Permissions:ProductsGroupDescription"));
            g.Permission("products")
                .DisplayName(LocalizableString.Create<AppResource>("Permissions:Products"))
                .Description(LocalizableString.Create<AppResource>("Permissions:ProductsDescription"));
        });
    }
}
