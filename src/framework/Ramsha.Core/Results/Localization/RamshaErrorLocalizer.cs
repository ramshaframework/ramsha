using System.Globalization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ramsha;

public interface IRamshaErrorLocalizer
{
    /// <summary>Returns a request-culture snapshot without mutating the original result.</summary>
    RamshaErrorResult Localize(IRamshaErrorResult error);
}

public class RamshaErrorLocalizer(
    IStringLocalizerFactory factory,
    IOptions<RamshaErrorLocalizationOptions> options,
    ILogger<RamshaErrorLocalizer> logger) : IRamshaErrorLocalizer
{
    public RamshaErrorResult Localize(IRamshaErrorResult error)
        => error.LocalizeMessages(Translate);

    private string? Translate(string code, object?[]? arguments)
    {
        if (options.Value.ResourceType is not { } resourceType) return code;
        try
        {
            var localizer = factory.Create(resourceType);
            var text = localizer[code];
            // Do not format a missing key (which may itself contain braces).
            if (text.ResourceNotFound || string.IsNullOrWhiteSpace(text.Value)) return code;
            return arguments is { Length: > 0 } ? localizer[code, arguments].Value : text.Value;
        }
        catch (Exception exception)
        {
            // A malformed template or unavailable translation store must not
            // replace the original error. Never log raw argument values here.
            logger.LogWarning(exception, "Could not localize Ramsha error code {Code}", code);
            return code;
        }
    }
}

public static class RamshaErrorLocalizationExtensions
{
    /// <summary>
    /// Localizes blank messages using Code, including field errors. The callback
    /// supplies a composite-format template; arguments use CurrentCulture.
    /// Explicit messages are preserved. Missing/invalid templates fall back to Code.
    /// </summary>
    public static RamshaErrorResult WithLocalizedMessages(this IRamshaErrorResult error, Func<string, string?> translate)
    {
        ArgumentNullException.ThrowIfNull(translate);
        return error.LocalizeMessages((code, arguments) =>
        {
            var template = translate(code);
            if (template == code || string.IsNullOrWhiteSpace(template) || arguments is not { Length: > 0 })
                return template;
            try { return string.Format(CultureInfo.CurrentCulture, template, arguments); }
            catch (FormatException) { return code; }
        });
    }

    internal static RamshaErrorResult LocalizeMessages(this IRamshaErrorResult error,
        Func<string, object?[]?, string?> translate)
    {
        ArgumentNullException.ThrowIfNull(error);
        string? Message(string? code, string? message, object?[]? arguments)
        {
            if (!string.IsNullOrWhiteSpace(message)) return message;
            if (string.IsNullOrWhiteSpace(code)) return message;
            var translated = translate(code, arguments);
            return string.IsNullOrWhiteSpace(translated) ? code : translated;
        }

        return new(error.Status, error.Code, Message(error.Code, error.Message, error.LocalizationArguments),
            error.Errors?.Select(item => item with
            {
                Message = Message(item.Code, item.Message, item.LocalizationArguments)
            }).ToArray(), error.Context)
        { LocalizationArguments = error.LocalizationArguments };
    }
}
