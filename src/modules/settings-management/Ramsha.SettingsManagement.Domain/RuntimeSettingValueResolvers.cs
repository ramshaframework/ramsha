using Ramsha.Security.Users;
using Ramsha.Settings;

namespace Ramsha.SettingsManagement.Domain;

public class GlobalSettingValueResolver(ISettingStore store) : SettingValueResolver("G")
{
    public override async Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => (await TryResolveAsync<T>(def)).Value;
    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
        => store.TryGetValueAsync<T>(def, "G", string.Empty);
}

public class UserSettingValueResolver(ISettingStore store, ICurrentUser user) : SettingValueResolver("U")
{
    public override async Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => (await TryResolveAsync<T>(def)).Value;
    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
        => !user.IsAuthenticated() || string.IsNullOrWhiteSpace(user.Id)
            ? Task.FromResult(new SettingResolution<T>(false, default)) : store.TryGetValueAsync<T>(def, "U", user.Id);
}
