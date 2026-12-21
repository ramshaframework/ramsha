using Ramsha.Security.Users;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Domain;

/// <summary>
/// Explicit keys target a user; omitted keys resolve the current user. Authorization belongs to the application boundary.
/// </summary>
public class UserSettingManagerResolver(ISettingManagerStore store, ICurrentUser currentUser)
    : SettingManagerResolver(SettingProviderScope.User, store)
{
    /// <inheritdoc />
    public override Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey)
        => Task.FromResult<string?>(GetType() == typeof(UserSettingManagerResolver) ? NormalizeProviderKey(providerKey) : null);

    /// <inheritdoc />
    protected override string GetNormalizedProviderKey(string providerKey)
    {
        var key = string.IsNullOrWhiteSpace(providerKey) ? currentUser.Id : providerKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.AUserIdentifierIsRequired);
        }

        return key;
    }
}
