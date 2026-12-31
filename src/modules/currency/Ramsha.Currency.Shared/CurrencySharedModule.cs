using Microsoft.Extensions.DependencyInjection;
using Ramsha.Localization;

namespace Ramsha.Currency.Shared;

/// <summary>
/// Shared module registering currency primitives and embedded localization resources.
/// </summary>
public class CurrencySharedModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context) => context.DependsOn<LocalizationModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Configure<RamshaLocalizationOptions>(options =>
        {
            if (!options.Resources.ContainsKey("RamshaCurrency"))
            {
                options.Resources.Add<RamshaCurrencyResource>()
                    .Extend<RamshaResource>()
                    .SetEmbeddedJson<RamshaCurrencyResource>("Ramsha.Currency.Shared.Resources.Currency");
            }

            if (!options.Resources.ContainsKey("RamshaCurrencyUi"))
            {
                options.Resources.Add<RamshaCurrencyUiResource>()
                    .ExposeToClient()
                    .SetEmbeddedJson<RamshaCurrencyUiResource>("Ramsha.Currency.Shared.Resources.CurrencyUi");
            }
        });
    }
}
