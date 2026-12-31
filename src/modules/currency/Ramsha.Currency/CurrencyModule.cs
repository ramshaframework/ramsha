using Ramsha.Currency.Api;
using Ramsha.Currency.Persistence;

namespace Ramsha.Currency;

/// <summary>
/// Built-in currency module bundling the currency API, application, domain,
/// shared contracts, and persistence layers.
/// </summary>
public class CurrencyModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<CurrencyApiModule>()
            .DependsOn<CurrencyPersistenceModule>();
}
