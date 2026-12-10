using Ramsha.Common.Domain;
namespace Ramsha.Organization.Domain;

/// <summary>Optional scoped membership. Does not replace or migrate Identity UserRoles.
/// A null BranchId is company-wide; it is never a wildcard for company selection.</summary>
public class OrganizationRoleAssignment : Entity<Guid>
{
    protected OrganizationRoleAssignment() { }
    public OrganizationRoleAssignment(Guid userId, Guid roleId, Guid companyId, Guid? branchId = null, DateTimeOffset? expiresAtUtc = null)
    {
        if (userId == Guid.Empty || roleId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty)
            throw new ArgumentException("Invalid scoped role assignment.");
        Id = Guid.NewGuid(); UserId = userId; RoleId = roleId; CompanyId = companyId; BranchId = branchId;
        ScopeKey = branchId?.ToString("D") ?? "*";
        Update(true, expiresAtUtc);
    }
    public Guid UserId { get; private set; }
    public Guid RoleId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid? BranchId { get; private set; }
    public string ScopeKey { get; private set; } = "*";
    public bool IsActive { get; private set; }
    public DateTimeOffset? ExpiresAtUtc { get; private set; }
    public void Update(bool active, DateTimeOffset? expiresAtUtc)
    { IsActive = active; ExpiresAtUtc = expiresAtUtc?.ToUniversalTime(); }
}
