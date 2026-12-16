using Ramsha.Settings;
using Ramsha.SettingsManagement.Shared;
namespace Ramsha.SettingsManagement.Domain;

public class GlobalSettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(SettingProviderScope.Global, store)
{
    public override Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey)
        => Task.FromResult<string?>(GetType() == typeof(GlobalSettingManagerResolver) ? NormalizeProviderKey(providerKey) : null);

    protected override string GetNormalizedProviderKey(string providerKey)
    {
        if (!string.IsNullOrEmpty(providerKey))
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.GlobalSettingsDoNotAcceptAProviderKey);
        return string.Empty;
    }
}
