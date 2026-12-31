using Ramsha.Authorization;
using Ramsha.Common.Contracts;

namespace Ramsha.Currency.Contracts;

/// <summary>
/// Contracts module registering currency permission definitions.
/// </summary>
public class CurrencyContractsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<CurrencySharedModule>()
            .DependsOn<CommonContractsModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Configure<RamshaPermissionOptions>(options =>
        {
            options.DefinitionProviders.Add<CurrencyPermissionsDefinition>();
        });
    }
}
