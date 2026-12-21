using Ramsha.Account.Api;
using Ramsha.Account.Application;
using Ramsha.Account.Web;

namespace Ramsha.Account;

/// <summary>
/// Aggregate module composing account application, API, and web features.
/// </summary>
public class AccountModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context
            .DependsOn<AccountApplicationModule>()
            .DependsOn<AccountApiModule>()
            .DependsOn<AccountWebModule>();
    }
}
