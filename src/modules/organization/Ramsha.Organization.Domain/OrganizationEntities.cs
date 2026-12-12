using Ramsha.Organization.Shared;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
namespace Ramsha.Organization.Domain;

public class Company : AggregateRoot<Guid>
{
    protected Company() { }
    public Company(string code, string displayName, Guid? groupId = null)
    { Id = Guid.NewGuid(); Code = OrganizationText.Code(code); DisplayName = OrganizationText.Name(displayName); GroupId = groupId; RaiseEvent(new CompanyCreatedIntegrationEvent(Id)); }
    public string Code { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public bool IsActive { get; private set; } = true;
    public Guid? GroupId { get; private set; }
    public void Update(string code, string displayName)
    {
        var cleanCode = OrganizationText.Code(code);
        var cleanName = OrganizationText.Name(displayName);
        Code = cleanCode; DisplayName = cleanName;
    }
    public void RemoveGroup() => GroupId = null;
    public void AssignGroup(Guid id) => GroupId = id != Guid.Empty ? id : throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.GroupIdIsRequired);
    public void SetActive(bool active) => IsActive = active;
}
public class CompanyGroup : Entity<Guid>
{
    protected CompanyGroup() { }
    public CompanyGroup(string code, string displayName) { Id = Guid.NewGuid(); Code = OrganizationText.Code(code); DisplayName = OrganizationText.Name(displayName); }
    public string Code { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public bool IsActive { get; private set; } = true;
    public void Update(string code, string displayName)
    {
        var cleanCode = OrganizationText.Code(code);
        var cleanName = OrganizationText.Name(displayName);
        Code = cleanCode; DisplayName = cleanName;
    }
    public void SetActive(bool active) => IsActive = active;
}
public class Branch : AggregateRoot<Guid>
{
    protected Branch() { }
    public Branch(Guid companyId, string code, string displayName, BranchType type = BranchType.Standard, bool isMain = false)
    {
        if (companyId == Guid.Empty || !Enum.IsDefined(type)) throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranch);
        Id = Guid.NewGuid(); CompanyId = companyId; Code = OrganizationText.Code(code); DisplayName = OrganizationText.Name(displayName); Type = type; IsMain = isMain; RaiseEvent(new BranchCreatedIntegrationEvent(companyId, Id));
    }
    public Guid CompanyId { get; private set; }
    public string Code { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public BranchType Type { get; private set; }
    public bool IsMain { get; private set; }
    public bool IsActive { get; private set; } = true;
    public void Update(string code, string displayName, BranchType type)
    {
        var cleanCode = OrganizationText.Code(code);
        var cleanName = OrganizationText.Name(displayName);
        if (!Enum.IsDefined(type))
            throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranch);
        if (IsMain && type != Type)
            throw new RamshaErrorException(RamshaResultStatus.Conflict).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.SelectAnotherMainBranchBeforeChangingThisOne);
        Code = cleanCode; DisplayName = cleanName; Type = type;
    }
    public void SetMain(bool value) => IsMain = value;
    public void SetActive(bool value) => IsActive = value;
}
public class GlobalOrganizationAccess : Entity
{
    protected GlobalOrganizationAccess() { }
    public GlobalOrganizationAccess(Guid userId) { UserId = userId != Guid.Empty ? userId : throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.UserIdIsRequired); }
    public Guid UserId { get; private set; }
    public override object GetId() => UserId;
}
public class UserCompanyAccess : Entity
{
    protected UserCompanyAccess() { }
    public UserCompanyAccess(Guid userId, Guid companyId, BranchAccessMode mode)
    { if (userId == Guid.Empty || companyId == Guid.Empty) throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidMembership); UserId = userId; CompanyId = companyId; ChangeBranchAccessMode(mode); }
    public Guid UserId { get; private set; }
    public Guid CompanyId { get; private set; }
    public BranchAccessMode BranchAccessMode { get; private set; }
    public void ChangeBranchAccessMode(BranchAccessMode mode) { if (!Enum.IsDefined(mode)) throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidAccessMode); BranchAccessMode = mode; }
    public override object[] GetId() => [UserId, CompanyId];
}
public class UserBranchAccess : Entity
{
    protected UserBranchAccess() { }
    public UserBranchAccess(Guid userId, Guid companyId, Guid branchId)
    { if (userId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty) throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranchMembership); UserId = userId; CompanyId = companyId; BranchId = branchId; }
    public Guid UserId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid BranchId { get; private set; }
    public override object[] GetId() => [UserId, CompanyId, BranchId];
}
internal static class OrganizationText
{
    internal static string Code(string? value)
    { var clean = value?.Trim().ToUpperInvariant(); return !string.IsNullOrEmpty(clean) && clean.Length <= 50 ? clean : throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CodeMustContain1To50Characters); }
    internal static string Name(string? value)
    { var clean = value?.Trim(); return !string.IsNullOrEmpty(clean) && clean.Length <= 250 ? clean : throw new RamshaErrorException(RamshaResultStatus.Invalid).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.DisplayNameMustContain1To250Characters); }
}
