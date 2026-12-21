using Ramsha.Settings;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Setting management resolver for the global (<c>"G"</c>) provider scope.
/// </summary>
public class GlobalSettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(SettingProviderScope.Global, store)
{
    /// <inheritdoc />
    public override Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey)
        => Task.FromResult<string?>(GetType() == typeof(GlobalSettingManagerResolver) ? NormalizeProviderKey(providerKey) : null);

    /// <inheritdoc />
    protected override string GetNormalizedProviderKey(string providerKey)
    {
        if (!string.IsNullOrEmpty(providerKey))
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.GlobalSettingsDoNotAcceptAProviderKey);
        }

        return string.Empty;
    }
}
