using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Built-in setting provider scope identifiers and scope validation helper.
/// </summary>
public static class SettingProviderScope
{
    /// <summary>Global provider scope identifier.</summary>
    public const string Global = "G";

    /// <summary>User provider scope identifier.</summary>
    public const string User = "U";

    /// <summary>Validates provider name and key length constraints.</summary>
    public static void Validate(string providerName, string? providerKey)
    {
        if (string.IsNullOrWhiteSpace(providerName) || providerName.Length > 32 || (providerKey?.Length ?? 0) > 192)
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.InvalidSettingsProviderScope);
        }
    }
}
