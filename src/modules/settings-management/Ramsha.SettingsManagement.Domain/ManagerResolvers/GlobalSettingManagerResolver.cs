using Ramsha.SettingsManagement.Shared;
namespace Ramsha.SettingsManagement.Domain;

public class GlobalSettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(SettingProviderScope.Global, store)
{
    protected override string GetNormalizedProviderKey(string providerKey)
    {
        if (!string.IsNullOrEmpty(providerKey))
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.GlobalSettingsDoNotAcceptAProviderKey);
        return string.Empty;
    }
}
