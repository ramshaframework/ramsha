using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using Ramsha.Permissions.Domain;
using System.Security.Claims;
namespace Ramsha.Permissions.Application;
internal static class PrincipalUserIdHelper
{
    public static bool TryGetAuthenticatedUserId(ClaimsPrincipal? principal, out Guid userId)
    {
        userId = Guid.Empty;
        if (principal is null || !principal.Identities.Any(i => i.IsAuthenticated))
            return false;
        var raw = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("sub")?.Value;
        return Guid.TryParse(raw, out userId) && userId != Guid.Empty;
    }
    // Bootstrap is an explicit trusted service API, never a claim bypass.
    public static bool HasBootstrapManagementClaim(ClaimsPrincipal? principal) => false;
    public static string? GetUserName(ClaimsPrincipal? principal)
        => principal?.Identity?.Name
            ?? principal?.FindFirst(ClaimTypes.Name)?.Value
            ?? principal?.FindFirst("unique_name")?.Value;
}
