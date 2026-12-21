namespace Ramsha.Auth.Shared;

/// <summary>
/// Standard error codes returned by account authentication endpoints.
/// </summary>
public static class RamshaAccountAuthErrorsCodes
{
    /// <summary>Common prefix for account authentication error codes.</summary>
    public const string ACCOUNT_AUTH_PREFIX = "AccountAuth:";

    /// <summary>Default invalid-credentials error code.</summary>
    public const string Default = ACCOUNT_AUTH_PREFIX + nameof(Default);

    /// <summary>Error code indicating two-factor verification is required.</summary>
    public const string RequiresTwoFactor = ACCOUNT_AUTH_PREFIX + nameof(RequiresTwoFactor);

    /// <summary>Error code indicating the user is not allowed to sign in.</summary>
    public const string IsNotAllowed = ACCOUNT_AUTH_PREFIX + nameof(IsNotAllowed);

    /// <summary>Error code indicating the user account is locked out.</summary>
    public const string IsLockedOut = ACCOUNT_AUTH_PREFIX + nameof(IsLockedOut);
}
