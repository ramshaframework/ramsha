using Microsoft.AspNetCore.Identity;

namespace Ramsha.Identity.Domain;

/// <summary>Preserves the Identity error contract while carrying response-time localization metadata.</summary>
internal sealed class LocalizedIdentityError : IdentityError
{
    private LocalizedIdentityError(string code, string key, string fallback, object?[] arguments)
    {
        Code = code;
        Description = fallback;
        LocalizationKey = key;
        Arguments = arguments;
    }

    public string LocalizationKey { get; }
    public object?[] Arguments { get; }

    public static LocalizedIdentityError Create(string code, string key, string fallback, params object?[] arguments)
        => new(code, key, fallback, arguments);
}
