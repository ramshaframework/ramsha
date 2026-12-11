using Ramsha.Organization.Shared;
using Ramsha.Common.Domain;
namespace Ramsha.Organization.Domain;

/// <summary>Explicit user-role membership in one company and its branches. Never implies global UserRole membership or organization access.</summary>
public class RoleCompanyAssignment : Entity<Guid>
{
    protected RoleCompanyAssignment() { }
    public RoleCompanyAssignment(Guid userId, Guid roleId, Guid companyId, DateTimeOffset? expiresAtUtc = null)
    {
        if (userId == Guid.Empty || roleId == Guid.Empty || companyId == Guid.Empty)
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidRoleAssignment);
        Id = Guid.NewGuid(); UserId = userId; RoleId = roleId; CompanyId = companyId;
        Update(true, expiresAtUtc);
    }
    public Guid UserId { get; private set; }
    public Guid RoleId { get; private set; }
    public Guid CompanyId { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset? ExpiresAtUtc { get; private set; }
    public void Update(bool active, DateTimeOffset? expiresAtUtc)
    { IsActive = active; ExpiresAtUtc = expiresAtUtc?.ToUniversalTime(); }
}
