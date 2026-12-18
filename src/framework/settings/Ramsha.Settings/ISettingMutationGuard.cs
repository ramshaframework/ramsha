namespace Ramsha.Settings;

/// <summary>Additional owner-defined authorization at the application boundary, including resets.
/// It does not replace normal settings authorization. Trusted domain managers bypass this gate.</summary>
public interface ISettingMutationGuard
{
    Task AuthorizeAsync(SettingDefinition definition, string providerName, string? providerKey, bool resetting);
}

/// <summary>Post-commit notification only. Secret values must be redacted by the writer.</summary>
public sealed record SettingChange(string Name, string ProviderName, string? ProviderKey, bool IsReset, string? ValueJson);

public interface ISettingChangeObserver
{
    Task OnCommittedAsync(SettingChange change);
}
