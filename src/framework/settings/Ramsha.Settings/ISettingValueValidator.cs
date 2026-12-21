namespace Ramsha.Settings;

/// <summary>
/// Owning modules can validate typed setting values before management writes.
/// <see langword="null"/> means reset and does not need validation. Implementations must not
/// mutate definitions or assume the target equals the caller's active scope.
/// </summary>
public interface ISettingValueValidator
{
    /// <summary>
    /// Validates a non-null setting value for the specified target scope.
    /// </summary>
    /// <param name="definition">The setting definition being modified.</param>
    /// <param name="value">The proposed value.</param>
    /// <param name="providerName">The target provider scope name.</param>
    /// <param name="providerKey">The target provider scope key.</param>
    Task ValidateAsync(SettingDefinition definition, object value, string providerName, string? providerKey);
}

/// <summary>
/// Shared helper for executing option validation and registered <see cref="ISettingValueValidator"/> instances.
/// </summary>
public static class SettingValueValidation
{
    /// <summary>
    /// Validates a proposed setting value when non-null; skips validation for resets (<see langword="null"/>).
    /// </summary>
    /// <param name="definition">The setting definition being modified.</param>
    /// <param name="value">The proposed value, or <see langword="null"/> when resetting.</param>
    /// <param name="providerName">The target provider scope name.</param>
    /// <param name="providerKey">The target provider scope key.</param>
    /// <param name="options">The setting options service used to validate selectable options.</param>
    /// <param name="validators">Optional module-supplied custom validators.</param>
    public static async Task ValidateAsync(
        SettingDefinition definition,
        object? value,
        string providerName,
        string? providerKey,
        ISettingOptionsService options,
        IEnumerable<ISettingValueValidator>? validators = null)
    {
        if (value is null)
        {
            return;
        }

        await options.ValidateAsync(definition, value, providerName, providerKey);
        foreach (var validator in validators ?? [])
        {
            await validator.ValidateAsync(definition, value, providerName, providerKey);
        }
    }
}
