using Ramsha.Account.Auth.ApiAuth;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling API cookie authentication.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>Registers <see cref="AccountApiAuthModule"/>.</summary>
    public static RamshaBuilder AddAccountApiAuth(this RamshaBuilder builder)
    {
        builder.AddModule<AccountApiAuthModule>();
        return builder;
    }
}
