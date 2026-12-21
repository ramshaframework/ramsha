using Microsoft.Extensions.DependencyInjection;
using Ramsha.Account.Contracts;
using Ramsha.Common.Application;
using Ramsha.Identity.Domain;

namespace Ramsha.Account.Application;

/// <summary>
/// Application module registering account management services.
/// </summary>
public class AccountApplicationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<AccountContractsModule>()
            .DependsOn<IdentityDomainModule>()
            .DependsOn<CommonApplicationModule>();
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddAccountApplicationServices();
    }
}
