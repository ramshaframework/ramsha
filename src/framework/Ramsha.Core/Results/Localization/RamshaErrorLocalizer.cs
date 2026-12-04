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
        => error.WithLocalizedMessages(Translate);

    private string? Translate(string code)
    {
        if (options.Value.ResourceType is not { } resourceType) return code;
        try
        {
            var text = factory.Create(resourceType)[code];
            return text.ResourceNotFound ? code : text.Value;
        }
        catch (Exception exception)
        {
            // Producing an error response must still work if the translation DB
            // or its cache is unavailable. Never replace the original error.
            logger.LogWarning(exception, "Could not localize Ramsha error code {Code}", code);
            return code;
        }
    }
}

public static class RamshaErrorLocalizationExtensions
{
    /// <summary>
    /// Localizes blank messages using Code, including field errors. Explicit
    /// messages are preserved. Missing/blank translations fall back to Code.
    /// </summary>
    public static RamshaErrorResult WithLocalizedMessages(this IRamshaErrorResult error, Func<string, string?> translate)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(translate);
        string? Message(string? code, string? message)
        {
            if (!string.IsNullOrWhiteSpace(message)) return message;
            if (string.IsNullOrWhiteSpace(code)) return message;
            var translated = translate(code);
            return string.IsNullOrWhiteSpace(translated) ? code : translated;
        }

        return new(error.Status, error.Code, Message(error.Code, error.Message),
            error.Errors?.Select(item => item with { Message = Message(item.Code, item.Message) }).ToArray(), error.Context);
    }
}
