using Ramsha.Account.Auth.JwtAuth;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling JWT authentication.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>Registers <see cref="AccountJwtAuthModule"/>.</summary>
    public static RamshaBuilder AddAccountJwtAuth(this RamshaBuilder builder)
    {
        builder.AddModule<AccountJwtAuthModule>();
        return builder;
    }
}
