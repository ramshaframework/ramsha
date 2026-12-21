using Ramsha.Account.Auth.WebAuth;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling MVC web authentication.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>Registers <see cref="AccountWebAuthModule"/>.</summary>
    public static RamshaBuilder AddAccountWebAuth(this RamshaBuilder builder)
    {
        builder.AddModule<AccountWebAuthModule>();
        return builder;
    }
}
