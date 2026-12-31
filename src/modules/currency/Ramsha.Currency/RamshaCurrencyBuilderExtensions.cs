using Ramsha.Currency;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling the currency module.
/// </summary>
public static class RamshaCurrencyBuilderExtensions
{
    /// <summary>Registers <see cref="CurrencyModule"/>.</summary>
    public static RamshaBuilder AddCurrency(this RamshaBuilder builder) => builder.AddModule<CurrencyModule>();
}
