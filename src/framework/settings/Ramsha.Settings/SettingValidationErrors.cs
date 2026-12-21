namespace Ramsha.Settings;

/// <summary>
/// Shared framework keys are supplied by <c>RamshaResource</c>, never by a management module.
/// </summary>
internal static class SettingValidationErrors
{
    internal static RamshaErrorException Invalid(string key, params object?[] arguments)
        => new(RamshaResultStatus.Invalid) { LocalizationKey = key, LocalizationArguments = arguments };
}
