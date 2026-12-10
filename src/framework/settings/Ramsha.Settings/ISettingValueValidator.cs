namespace Ramsha.Settings;

/// <summary>Owning modules can validate typed setting values before management
/// writes. Null means reset and does not need validation. Implementations must not
/// mutate definitions or assume the target equals the caller's active scope.</summary>
public interface ISettingValueValidator
{
    Task ValidateAsync(SettingDefinition definition, object value, string providerName, string? providerKey);
}

public static class SettingValueValidation
{
    public static async Task ValidateAsync(SettingDefinition definition, object? value,
        string providerName, string? providerKey, ISettingOptionsService options,
        IEnumerable<ISettingValueValidator>? validators = null)
    {
        if (value is null) return;
        await options.ValidateAsync(definition, value, providerName, providerKey);
        foreach (var validator in validators ?? [])
            await validator.ValidateAsync(definition, value, providerName, providerKey);
    }
}
