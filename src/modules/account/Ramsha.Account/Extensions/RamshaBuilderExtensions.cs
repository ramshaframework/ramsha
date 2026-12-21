using Ramsha.Account;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling the account module.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>Registers <see cref="AccountModule"/>.</summary>
    public static RamshaBuilder AddAccount(this RamshaBuilder builder)
    {
        builder.AddModule<AccountModule>();
        return builder;
    }
}
