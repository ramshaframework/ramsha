namespace Ramsha.Authorization;

/// <summary>Optional direct stored state. Deny is consumed inside a scope chain, not
/// returned as a global veto by the built-in organization resolvers.</summary>
public interface IPermissionStateStore
{
    Task<PermissionStatus> GetStateAsync(string permissionName, string providerName, string providerKey);
}

public static class PermissionStateStoreExtensions
{
    /// <summary>Legacy stores contain positive grants only.</summary>
    public static async Task<PermissionStatus> GetDirectStateAsync(this IPermissionStore store,
        string permissionName, string providerName, string providerKey)
        => store is IPermissionStateStore states
            ? await states.GetStateAsync(permissionName, providerName, providerKey)
            : await store.IsAssignedAsync(permissionName, providerName, providerKey)
                ? PermissionStatus.Allow : PermissionStatus.None;
}
