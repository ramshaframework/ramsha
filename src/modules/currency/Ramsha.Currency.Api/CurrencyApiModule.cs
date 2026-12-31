using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Currency.Application;
using Ramsha.Currency.Contracts;

namespace Ramsha.Currency.Api;

/// <summary>
/// API module registering currency HTTP controllers.
/// </summary>
public class CurrencyApiModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<CurrencyApplicationModule>()
            .DependsOn<CurrencyContractsModule>()
            .DependsOn<AspNetCoreMvcModule>();

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
        => context.PrepareOptions<IMvcBuilder>(mvc => mvc.AddApplicationPart(typeof(CurrenciesController).Assembly));
}
