namespace Ramsha;

/// <summary>
/// Attach culture-independent message metadata while preserving status and error Code.
/// Translation happens at the response boundary, not inside domain transactions.
/// </summary>
public static class RamshaLocalizedMessageExtensions
{
    /// <summary>Attaches localization key, resource type, and format arguments to a <see cref="RamshaErrorResult"/>.</summary>
    public static RamshaErrorResult WithLocalizedMessage<TResource>(this RamshaErrorResult error, string key, params object?[] arguments)
        => error with { Message = null, LocalizationKey = key, LocalizationResourceType = typeof(TResource), LocalizationArguments = arguments };

    /// <summary>Attaches localization key, resource type, and format arguments to a <see cref="NamedError"/>.</summary>
    public static NamedError WithLocalizedMessage<TResource>(this NamedError error, string key, params object?[] arguments)
        => error with { Message = null, LocalizationKey = key, LocalizationResourceType = typeof(TResource), LocalizationArguments = arguments };

    /// <summary>Attaches localization key, resource type, and format arguments to a <see cref="RamshaErrorException"/>.</summary>
    public static RamshaErrorException WithLocalizedMessage<TResource>(this RamshaErrorException error, string key, params object?[] arguments)
    {
        // Module call sites construct these exceptions with a blank message.
        error.LocalizationKey = key;
        error.LocalizationResourceType = typeof(TResource);
        error.LocalizationArguments = arguments;
        return error;
    }
}
