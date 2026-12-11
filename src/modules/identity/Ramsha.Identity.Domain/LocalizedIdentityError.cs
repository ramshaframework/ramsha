using Microsoft.AspNetCore.Identity;

namespace Ramsha.Identity.Domain;

/// <summary>Preserves the Identity error contract while carrying response-time localization metadata.</summary>
internal sealed class LocalizedIdentityError(string code, string key, string fallback, params object?[] arguments) : IdentityError
{
    public string LocalizationKey { get; } = key;
    public object?[] Arguments { get; } = arguments;

    public static LocalizedIdentityError Create(string code, string key, string fallback, params object?[] arguments)
        => new(code, key, fallback, arguments) { Code = code, Description = fallback };
}
