using Ramsha.Common.Domain;
using Ramsha.Identity.Contracts;
using Ramsha.Organization.Contracts;

namespace Ramsha.Organization.Identity;

/// <summary>Organization projection of the shared Identity directory; no duplicate user/role queries.</summary>
public sealed class IdentityOrganizationDirectory(IIdentityDirectory<Guid> directory)
    : IOrganizationRoleDirectory, IUserExistenceChecker
{
    public async Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default)
        => userId != Guid.Empty && await directory.FindUserAsync(userId, cancellationToken) is not null;
    public async Task<bool> IsActiveUserAsync(Guid userId, CancellationToken cancellationToken = default)
        => userId != Guid.Empty && await directory.FindUserAsync(userId, cancellationToken) is { IsLockedOut: false };
    public async Task<OrganizationRoleInfo?> FindRoleAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        var role = roleId == Guid.Empty ? null : await directory.FindRoleByIdAsync(roleId, cancellationToken);
        return string.IsNullOrWhiteSpace(role?.Name) ? null : new(role.Id, role.Name);
    }
}
