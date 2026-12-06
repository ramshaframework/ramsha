namespace Ramsha.SettingsManagement.Domain;

public class GlobalSettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(SettingProviderScope.Global, store)
{
    protected override string GetNormalizedProviderKey(string providerKey)
    {
        if (!string.IsNullOrEmpty(providerKey))
            throw new RamshaErrorException((RamshaResultStatus)400, "Global settings do not accept a provider key.");
        return string.Empty;
    }
}
