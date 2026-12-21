using Ramsha.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>
/// Permission value resolver that evaluates direct user grants (provider name <c>U</c>).
/// </summary>
/// <param name="store">The persisted permission store.</param>
public class UserPermissionValueResolver(IPermissionStore store)
    : PermissionValueResolver("U")
{
    /// <inheritdoc />
    public override async Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
    {
        var userId = context.Principal.FindAuthenticatedUserId();
        if (userId is null)
        {
            return PermissionStatus.None;
        }

        var result = await store.IsAssignedAsync(context.Permission.Name, GetProviderName(), userId);
        return result ? PermissionStatus.Allow : PermissionStatus.None;
    }
}
