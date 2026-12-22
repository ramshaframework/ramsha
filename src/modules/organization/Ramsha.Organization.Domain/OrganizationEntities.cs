using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Domain;

/// <summary>
/// Aggregate root representing a legal entity / company within the organization hierarchy.
/// </summary>
public class Company : AggregateRoot<Guid>
{
    /// <summary>Initializes an empty instance for ORM materialization.</summary>
    protected Company()
    {
    }

    /// <summary>Creates a new company and raises <see cref="CompanyCreatedIntegrationEvent"/>.</summary>
    public Company(string code, string displayName, Guid? groupId = null)
    {
        Id = Guid.NewGuid();
        Code = OrganizationText.Code(code);
        DisplayName = OrganizationText.Name(displayName);
        GroupId = groupId;
        RaiseEvent(new CompanyCreatedIntegrationEvent(Id));
    }

    /// <summary>Gets the normalized company code.</summary>
    public string Code { get; private set; } = "";

    /// <summary>Gets the company display name.</summary>
    public string DisplayName { get; private set; } = "";

    /// <summary>Gets a value indicating whether the company is active.</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>Gets the optional owning company group identifier.</summary>
    public Guid? GroupId { get; private set; }

    /// <summary>Updates the company code and display name.</summary>
    public void Update(string code, string displayName)
    {
        var cleanCode = OrganizationText.Code(code);
        var cleanName = OrganizationText.Name(displayName);
        Code = cleanCode;
        DisplayName = cleanName;
    }

    /// <summary>Detaches the company from its group.</summary>
    public void RemoveGroup() => GroupId = null;

    /// <summary>Assigns the company to the specified group identifier.</summary>
    public void AssignGroup(Guid id)
        => GroupId = id != Guid.Empty
            ? id
            : throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.GroupIdIsRequired);

    /// <summary>Sets the company's active status.</summary>
    public void SetActive(bool active) => IsActive = active;
}

/// <summary>
/// Entity representing a logical grouping of companies.
/// </summary>
public class CompanyGroup : Entity<Guid>
{
    /// <summary>Initializes an empty instance for ORM materialization.</summary>
    protected CompanyGroup()
    {
    }

    /// <summary>Creates a new company group.</summary>
    public CompanyGroup(string code, string displayName)
    {
        Id = Guid.NewGuid();
        Code = OrganizationText.Code(code);
        DisplayName = OrganizationText.Name(displayName);
    }

    /// <summary>Gets the normalized group code.</summary>
    public string Code { get; private set; } = "";

    /// <summary>Gets the group display name.</summary>
    public string DisplayName { get; private set; } = "";

    /// <summary>Gets a value indicating whether the group is active.</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>Updates the group code and display name.</summary>
    public void Update(string code, string displayName)
    {
        var cleanCode = OrganizationText.Code(code);
        var cleanName = OrganizationText.Name(displayName);
        Code = cleanCode;
        DisplayName = cleanName;
    }

    /// <summary>Sets the group's active status.</summary>
    public void SetActive(bool active) => IsActive = active;
}

/// <summary>
/// Aggregate root representing a branch belonging to a <see cref="Company"/>.
/// </summary>
public class Branch : AggregateRoot<Guid>
{
    /// <summary>Initializes an empty instance for ORM materialization.</summary>
    protected Branch()
    {
    }

    /// <summary>Creates a new branch and raises <see cref="BranchCreatedIntegrationEvent"/>.</summary>
    public Branch(Guid companyId, string code, string displayName, BranchType type = BranchType.Standard, bool isMain = false)
    {
        if (companyId == Guid.Empty || !Enum.IsDefined(type))
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranch);
        }

        Id = Guid.NewGuid();
        CompanyId = companyId;
        Code = OrganizationText.Code(code);
        DisplayName = OrganizationText.Name(displayName);
        Type = type;
        IsMain = isMain;
        RaiseEvent(new BranchCreatedIntegrationEvent(companyId, Id));
    }

    /// <summary>Gets the owning company identifier.</summary>
    public Guid CompanyId { get; private set; }

    /// <summary>Gets the normalized branch code.</summary>
    public string Code { get; private set; } = "";

    /// <summary>Gets the branch display name.</summary>
    public string DisplayName { get; private set; } = "";

    /// <summary>Gets the branch classification type.</summary>
    public BranchType Type { get; private set; }

    /// <summary>Gets whether this branch is marked as the main branch for its type.</summary>
    public bool IsMain { get; private set; }

    /// <summary>Gets whether this branch is active.</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>Updates the branch code, display name, and classification type.</summary>
    public void Update(string code, string displayName, BranchType type)
    {
        var cleanCode = OrganizationText.Code(code);
        var cleanName = OrganizationText.Name(displayName);
        if (!Enum.IsDefined(type))
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranch);
        }

        if (IsMain && type != Type)
        {
            throw new RamshaErrorException(RamshaResultStatus.Conflict).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.SelectAnotherMainBranchBeforeChangingThisOne);
        }

        Code = cleanCode;
        DisplayName = cleanName;
        Type = type;
    }

    /// <summary>Sets whether this branch is the main branch.</summary>
    public void SetMain(bool value) => IsMain = value;

    /// <summary>Sets whether this branch is active.</summary>
    public void SetActive(bool value) => IsActive = value;
}

/// <summary>
/// Marker entity granting a user access across all active companies and branches.
/// </summary>
public class GlobalOrganizationAccess : Entity
{
    /// <summary>Initializes an empty instance for ORM materialization.</summary>
    protected GlobalOrganizationAccess()
    {
    }

    /// <summary>Creates a global access record for <paramref name="userId"/>.</summary>
    public GlobalOrganizationAccess(Guid userId)
    {
        UserId = userId != Guid.Empty
            ? userId
            : throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.UserIdIsRequired);
    }

    /// <summary>Gets the user identifier holding global access.</summary>
    public Guid UserId { get; private set; }

    /// <inheritdoc />
    public override object GetId() => UserId;
}

/// <summary>
/// Entity representing a user's membership and branch access mode within a company.
/// </summary>
public class UserCompanyAccess : Entity
{
    /// <summary>Initializes an empty instance for ORM materialization.</summary>
    protected UserCompanyAccess()
    {
    }

    /// <summary>Creates a company membership record.</summary>
    public UserCompanyAccess(Guid userId, Guid companyId, BranchAccessMode mode)
    {
        if (userId == Guid.Empty || companyId == Guid.Empty)
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidMembership);
        }

        UserId = userId;
        CompanyId = companyId;
        ChangeBranchAccessMode(mode);
    }

    /// <summary>Gets the user identifier.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Gets the company identifier.</summary>
    public Guid CompanyId { get; private set; }

    /// <summary>Gets the branch access mode.</summary>
    public BranchAccessMode BranchAccessMode { get; private set; }

    /// <summary>Updates the branch access mode after validating the enum value.</summary>
    public void ChangeBranchAccessMode(BranchAccessMode mode)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidAccessMode);
        }

        BranchAccessMode = mode;
    }

    /// <inheritdoc />
    public override object[] GetId() => [UserId, CompanyId];
}

/// <summary>
/// Entity granting a user explicit access to a specific branch within a company.
/// </summary>
public class UserBranchAccess : Entity
{
    /// <summary>Initializes an empty instance for ORM materialization.</summary>
    protected UserBranchAccess()
    {
    }

    /// <summary>Creates a branch access record.</summary>
    public UserBranchAccess(Guid userId, Guid companyId, Guid branchId)
    {
        if (userId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty)
        {
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranchMembership);
        }

        UserId = userId;
        CompanyId = companyId;
        BranchId = branchId;
    }

    /// <summary>Gets the user identifier.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Gets the company identifier.</summary>
    public Guid CompanyId { get; private set; }

    /// <summary>Gets the branch identifier.</summary>
    public Guid BranchId { get; private set; }

    /// <inheritdoc />
    public override object[] GetId() => [UserId, CompanyId, BranchId];
}

internal static class OrganizationText
{
    internal static string Code(string? value)
    {
        var clean = value?.Trim().ToUpperInvariant();
        return !string.IsNullOrEmpty(clean) && clean.Length <= 50
            ? clean
            : throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CodeMustContain1To50Characters);
    }

    internal static string Name(string? value)
    {
        var clean = value?.Trim();
        return !string.IsNullOrEmpty(clean) && clean.Length <= 250
            ? clean
            : throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.DisplayNameMustContain1To250Characters);
    }
}
