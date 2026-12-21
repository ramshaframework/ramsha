using Microsoft.Extensions.DependencyInjection;
using Ramsha.Account.Contracts;

namespace Ramsha.Account.Api;

/// <summary>
/// API module registering generic account registration, password reset, and email confirmation controllers.
/// </summary>
public class AccountApiModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<AccountContractsModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<IMvcBuilder>(builder =>
        {
            builder.AddAccountGenericControllers();
        });
    }
}
