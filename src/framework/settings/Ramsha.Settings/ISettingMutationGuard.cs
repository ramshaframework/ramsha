namespace Ramsha.Settings;

/// <summary>
/// Additional owner-defined authorization at the application boundary, including resets.
/// It does not replace normal settings authorization. Trusted domain managers bypass this gate.
/// </summary>
public interface ISettingMutationGuard
{
    /// <summary>
    /// Authorizes modifying or resetting <paramref name="definition"/> for the specified target scope.
    /// </summary>
    /// <param name="definition">The target setting definition.</param>
    /// <param name="providerName">The target provider name.</param>
    /// <param name="providerKey">The target provider key.</param>
    /// <param name="resetting">Whether the operation resets the override to its inherited/default value.</param>
    Task AuthorizeAsync(SettingDefinition definition, string providerName, string? providerKey, bool resetting);
}

/// <summary>
/// Post-commit notification only. Secret values must be redacted by the writer.
/// </summary>
/// <param name="Name">The setting name.</param>
/// <param name="ProviderName">The modified provider scope name.</param>
/// <param name="ProviderKey">The modified provider scope key.</param>
/// <param name="IsReset">Whether the override was removed/reset.</param>
/// <param name="ValueJson">The serialized new value (or redacted placeholder for secrets).</param>
public sealed record SettingChange(
    string Name,
    string ProviderName,
    string? ProviderKey,
    bool IsReset,
    string? ValueJson);

/// <summary>
/// Receives notifications after a setting value change has been committed.
/// </summary>
public interface ISettingChangeObserver
{
    /// <summary>
    /// Handles a committed setting change notification.
    /// </summary>
    /// <param name="change">Details of the committed setting change.</param>
    Task OnCommittedAsync(SettingChange change);
}
