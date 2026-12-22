namespace Ramsha.Identity.Contracts;

/// <summary>
/// Setting name constants for runtime identity password, lockout, sign-in, and user policies.
/// </summary>
public static class IdentitySettingNames
{
    /// <summary>Password complexity policy setting names.</summary>
    public static class Password
    {
        /// <summary>Minimum password length.</summary>
        public const string RequiredLength = "Identity:Password:RequiredLength";

        /// <summary>Minimum number of distinct characters.</summary>
        public const string RequiredUniqueChars = "Identity:Password:RequiredUniqueChars";

        /// <summary>Require at least one numeric digit.</summary>
        public const string RequireDigit = "Identity:Password:RequireDigit";

        /// <summary>Require at least one lowercase letter.</summary>
        public const string RequireLowercase = "Identity:Password:RequireLowercase";

        /// <summary>Require at least one uppercase letter.</summary>
        public const string RequireUppercase = "Identity:Password:RequireUppercase";

        /// <summary>Require at least one non-alphanumeric character.</summary>
        public const string RequireNonAlphanumeric = "Identity:Password:RequireNonAlphanumeric";
    }

    /// <summary>Account lockout policy setting names.</summary>
    public static class Lockout
    {
        /// <summary>Whether lockout is enabled by default for new users.</summary>
        public const string AllowedForNewUsers = "Identity:Lockout:AllowedForNewUsers";

        /// <summary>Maximum failed attempts before lockout triggers.</summary>
        public const string MaxFailedAccessAttempts = "Identity:Lockout:MaxFailedAccessAttempts";

        /// <summary>Default lockout duration in minutes.</summary>
        public const string DefaultLockoutMinutes = "Identity:Lockout:DefaultLockoutMinutes";
    }

    /// <summary>Sign-in confirmation policy setting names.</summary>
    public static class SignIn
    {
        /// <summary>Require confirmed email before sign-in.</summary>
        public const string RequireConfirmedEmail = "Identity:SignIn:RequireConfirmedEmail";

        /// <summary>Require confirmed phone number before sign-in.</summary>
        public const string RequireConfirmedPhoneNumber = "Identity:SignIn:RequireConfirmedPhoneNumber";

        /// <summary>Require confirmed account before sign-in.</summary>
        public const string RequireConfirmedAccount = "Identity:SignIn:RequireConfirmedAccount";
    }

    /// <summary>User validation policy setting names.</summary>
    public static class User
    {
        /// <summary>Require unique email addresses across users.</summary>
        public const string RequireUniqueEmail = "Identity:User:RequireUniqueEmail";

        /// <summary>Allowed characters in usernames.</summary>
        public const string AllowedUserNameCharacters = "Identity:User:AllowedUserNameCharacters";
    }

    /// <summary>Read-only list of all identity policy setting names.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[]
    {
        Password.RequiredLength,
        Password.RequiredUniqueChars,
        Password.RequireDigit,
        Password.RequireLowercase,
        Password.RequireUppercase,
        Password.RequireNonAlphanumeric,
        Lockout.AllowedForNewUsers,
        Lockout.MaxFailedAccessAttempts,
        Lockout.DefaultLockoutMinutes,
        SignIn.RequireConfirmedEmail,
        SignIn.RequireConfirmedPhoneNumber,
        SignIn.RequireConfirmedAccount,
        User.RequireUniqueEmail,
        User.AllowedUserNameCharacters,
    });
}
