using System.Globalization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ramsha;

/// <summary>
/// Resolves localized messages for <see cref="IRamshaErrorResult"/> instances in the active request culture.
/// </summary>
public interface IRamshaErrorLocalizer
{
    /// <summary>Returns a request-culture snapshot without mutating the original result.</summary>
    RamshaErrorResult Localize(IRamshaErrorResult error);
}

/// <summary>
/// Default <see cref="IRamshaErrorLocalizer"/> backed by <see cref="IStringLocalizerFactory"/>.
/// </summary>
public class RamshaErrorLocalizer(
    IStringLocalizerFactory factory,
    IOptions<RamshaErrorLocalizationOptions> options,
    ILogger<RamshaErrorLocalizer> logger) : IRamshaErrorLocalizer
{
    /// <inheritdoc />
    public RamshaErrorResult Localize(IRamshaErrorResult error)
        => error.LocalizeMessages(Translate);

    private string? Translate(string code, object?[]? arguments, Type? resourceType)
    {
        try
        {
            // An application resource can override module messages. Fall back to the
            // owning module without changing the machine-readable error code.
            foreach (var type in new[] { options.Value.ResourceType, resourceType }.OfType<Type>().Distinct())
            {
                var localizer = factory.Create(type);
                var text = localizer[code];
                if (text.ResourceNotFound || string.IsNullOrWhiteSpace(text.Value))
                {
                    continue;
                }

                return arguments is { Length: > 0 } ? localizer[code, arguments!].Value : text.Value;
            }

            return code;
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

/// <summary>
/// Extension methods for producing localized copies of <see cref="IRamshaErrorResult"/> instances.
/// </summary>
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
        return error.LocalizeMessages((code, arguments, _) =>
        {
            var template = translate(code);
            if (template == code || string.IsNullOrWhiteSpace(template) || arguments is not { Length: > 0 })
            {
                return template;
            }

            try
            {
                return string.Format(CultureInfo.CurrentCulture, template, arguments);
            }
            catch (FormatException)
            {
                return code;
            }
        });
    }

    internal static RamshaErrorResult LocalizeMessages(
        this IRamshaErrorResult error,
        Func<string, object?[]?, Type?, string?> translate)
    {
        ArgumentNullException.ThrowIfNull(error);

        string? Message(string? code, string? message, object?[]? arguments, Type? resourceType)
        {
            if (!string.IsNullOrWhiteSpace(message))
            {
                return message;
            }

            if (string.IsNullOrWhiteSpace(code))
            {
                return message;
            }

            var translated = translate(code, arguments, resourceType);
            return string.IsNullOrWhiteSpace(translated) ? code : translated;
        }

        return new(
            error.Status,
            error.Code,
            Message(error.LocalizationKey ?? error.Code, error.Message, error.LocalizationArguments, error.LocalizationResourceType),
            error.Errors?.Select(item => item with
            {
                Message = Message(item.LocalizationKey ?? item.Code, item.Message, item.LocalizationArguments, item.LocalizationResourceType)
            }).ToArray(),
            error.Context)
        {
            LocalizationArguments = error.LocalizationArguments,
            LocalizationKey = error.LocalizationKey,
            LocalizationResourceType = error.LocalizationResourceType
        };
    }
}
