using System.Text.Json;

namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Request payload for updating or resetting a setting value within a provider scope.
/// </summary>
public class SetSettingInfo
{
    /// <summary>Gets or sets the JSON value, or <see langword="null"/> to reset the override.</summary>
    public JsonElement? SettingValue { get; set; }

    /// <summary>Gets or sets the target setting provider name.</summary>
    [System.ComponentModel.DataAnnotations.Required]
    public string ProviderName { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional target provider key.</summary>
    public string? ProviderKey { get; set; }
}
