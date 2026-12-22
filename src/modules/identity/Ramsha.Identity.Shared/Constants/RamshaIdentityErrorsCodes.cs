namespace Ramsha.Identity.Shared;

/// <summary>
/// Error code constants for the identity module.
/// </summary>
public static class RamshaIdentityErrorsCodes
{
    /// <summary>Prefix applied to identity error codes.</summary>
    public const string IDENTITY_PREFIX = "Identity:";

    /// <summary>Default generic identity error code.</summary>
    public const string Default = IDENTITY_PREFIX + nameof(Default);

    /// <summary>Error code returned when a valid username cannot be generated from an email.</summary>
    public const string GenerateUsernameErrorCode = IDENTITY_PREFIX + nameof(GenerateUsernameErrorCode);

    /// <summary>Indicates sign-in requires two-factor verification.</summary>
    public const string RequiresTwoFactor = nameof(RequiresTwoFactor);

    /// <summary>Indicates sign-in is disallowed for the user.</summary>
    public const string IsNotAllowed = nameof(IsNotAllowed);

    /// <summary>Indicates the user account is locked out.</summary>
    public const string IsLockedOut = nameof(IsLockedOut);
}
