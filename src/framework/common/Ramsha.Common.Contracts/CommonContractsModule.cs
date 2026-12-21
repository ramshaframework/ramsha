using Ramsha.Authorization;
using Ramsha.LocalMessaging.Abstractions;

namespace Ramsha.Common.Contracts;

/// <summary>
/// Shared contracts module bundling authorization and messaging abstractions.
/// </summary>
public class CommonContractsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);

        context
            .DependsOn<AuthorizationModule>()
            .DependsOn<LocalMessagingAbstractionsModule>();
    }
}
