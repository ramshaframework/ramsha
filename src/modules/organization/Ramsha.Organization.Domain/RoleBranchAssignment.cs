using Ramsha.Common.Domain;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Domain;

/// <summary>
/// Explicit user-role membership in one branch. Never implies global UserRole membership or organization access.
/// </summary>
public class RoleBranchAssignment : Entity<Guid>
{
    /// <summary>Initializes an empty instance for ORM materialization.</summary>
    protected RoleBranchAssignment()
    {
    }

    /// <summary>Creates a branch-scoped role assignment.</summary>
    public RoleBranchAssignment(Guid userId, Guid roleId, Guid companyId, Guid branchId, DateTimeOffset? expiresAtUtc = null)
    {
        if (userId == Guid.Empty || roleId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty)
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidRoleAssignment);
        }

        Id = Guid.NewGuid();
        UserId = userId;
        RoleId = roleId;
        CompanyId = companyId;
        BranchId = branchId;
        Update(true, expiresAtUtc);
    }

    /// <summary>Gets the assigned user identifier.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Gets the assigned role identifier.</summary>
    public Guid RoleId { get; private set; }

    /// <summary>Gets the owning company identifier.</summary>
    public Guid CompanyId { get; private set; }

    /// <summary>Gets the target branch identifier.</summary>
    public Guid BranchId { get; private set; }

    /// <summary>Gets whether the assignment is active.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Gets the optional UTC expiration timestamp.</summary>
    public DateTimeOffset? ExpiresAtUtc { get; private set; }

    /// <summary>Updates the active status and normalized UTC expiration timestamp.</summary>
    public void Update(bool active, DateTimeOffset? expiresAtUtc)
    {
        IsActive = active;
        ExpiresAtUtc = expiresAtUtc?.ToUniversalTime();
    }
}
