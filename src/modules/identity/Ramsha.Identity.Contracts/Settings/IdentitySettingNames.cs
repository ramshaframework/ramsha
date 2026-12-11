namespace Ramsha.Identity.Contracts;

public static class IdentitySettingNames
{
    public static class Password
    {
        public const string RequiredLength = "Identity:Password:RequiredLength";
        public const string RequiredUniqueChars = "Identity:Password:RequiredUniqueChars";
        public const string RequireDigit = "Identity:Password:RequireDigit";
        public const string RequireLowercase = "Identity:Password:RequireLowercase";
        public const string RequireUppercase = "Identity:Password:RequireUppercase";
        public const string RequireNonAlphanumeric = "Identity:Password:RequireNonAlphanumeric";
    }
    public static class Lockout
    {
        public const string AllowedForNewUsers = "Identity:Lockout:AllowedForNewUsers";
        public const string MaxFailedAccessAttempts = "Identity:Lockout:MaxFailedAccessAttempts";
        public const string DefaultLockoutMinutes = "Identity:Lockout:DefaultLockoutMinutes";
    }
    public static class SignIn
    {
        public const string RequireConfirmedEmail = "Identity:SignIn:RequireConfirmedEmail";
        public const string RequireConfirmedPhoneNumber = "Identity:SignIn:RequireConfirmedPhoneNumber";
        public const string RequireConfirmedAccount = "Identity:SignIn:RequireConfirmedAccount";
    }
    public static class User
    {
        public const string RequireUniqueEmail = "Identity:User:RequireUniqueEmail";
        public const string AllowedUserNameCharacters = "Identity:User:AllowedUserNameCharacters";
    }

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
