using Ramsha.SettingsManagement.Shared;
namespace Ramsha.SettingsManagement.Domain;

public static class SettingProviderScope
{
    public const string Global = "G";
    public const string User = "U";
    public static void Validate(string providerName, string? providerKey)
    {
        if (string.IsNullOrWhiteSpace(providerName) || providerName.Length > 32 || (providerKey?.Length ?? 0) > 192)
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.InvalidSettingsProviderScope);
    }
}
