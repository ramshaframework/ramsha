namespace Ramsha.Organization.Shared;

/// <summary>
/// Localization keys for validation and domain errors emitted by the organization module.
/// </summary>
public static class OrganizationMessageKeys
{
    /// <summary>Error key for invalid organization setting provider keys.</summary>
    public const string InvalidSettingsProviderKey = "Organization:Messages:InvalidSettingsProviderKey";

    /// <summary>Error key requiring another main branch before modifying or deactivating the current one.</summary>
    public const string SelectAnotherMainBranchBeforeChangingThisOne = "Organization:Messages:SelectAnotherMainBranchBeforeChangingThisOne";

    /// <summary>Error key requiring a single valid <c>X-Company-Id</c> header.</summary>
    public const string ASingleValidXCompanyIdIsRequired = "Organization:Messages:ASingleValidXCompanyIdIsRequired";

    /// <summary>Error key indicating an active branch was not found.</summary>
    public const string ActiveBranchWasNotFound = "Organization:Messages:ActiveBranchWasNotFound";

    /// <summary>Error key indicating an active company was not found.</summary>
    public const string ActiveCompanyWasNotFound = "Organization:Messages:ActiveCompanyWasNotFound";

    /// <summary>Error key indicating authentication is required.</summary>
    public const string AuthenticationIsRequired = "Organization:Messages:AuthenticationIsRequired";

    /// <summary>Error key indicating a duplicate branch code.</summary>
    public const string BranchCodeAlreadyExists = "Organization:Messages:BranchCodeAlreadyExists";

    /// <summary>Error key indicating branch context is required by the endpoint.</summary>
    public const string BranchContextIsRequired = "Organization:Messages:BranchContextIsRequired";

    /// <summary>Error key indicating a branch is inactive or belongs to a different company.</summary>
    public const string BranchIsInactiveOrBelongsToAnotherCompany = "Organization:Messages:BranchIsInactiveOrBelongsToAnotherCompany";

    /// <summary>Error key indicating a branch was not found.</summary>
    public const string BranchWasNotFound = "Organization:Messages:BranchWasNotFound";

    /// <summary>Error key indicating a duplicate company code.</summary>
    public const string CompanyCodeAlreadyExists = "Organization:Messages:CompanyCodeAlreadyExists";

    /// <summary>Error key indicating a duplicate company group code.</summary>
    public const string CompanyGroupCodeAlreadyExists = "Organization:Messages:CompanyGroupCodeAlreadyExists";

    /// <summary>Error key indicating a company group is still referenced by companies.</summary>
    public const string CompanyGroupIsInUse = "Organization:Messages:CompanyGroupIsInUse";

    /// <summary>Error key indicating a company group was not found.</summary>
    public const string CompanyGroupWasNotFound = "Organization:Messages:CompanyGroupWasNotFound";

    /// <summary>Error key indicating a company was not found.</summary>
    public const string CompanyWasNotFound = "Organization:Messages:CompanyWasNotFound";

    /// <summary>Error key indicating duplicate branch code or main branch type on company creation.</summary>
    public const string DuplicateBranchCodeOrMainBranchType = "Organization:Messages:DuplicateBranchCodeOrMainBranchType";

    /// <summary>Error key indicating an assignment expiration timestamp must be in the future.</summary>
    public const string ExpirationMustBeInTheFuture = "Organization:Messages:ExpirationMustBeInTheFuture";

    /// <summary>Error key indicating an invalid branch access mode enum value.</summary>
    public const string InvalidBranchAccessMode = "Organization:Messages:InvalidBranchAccessMode";

    /// <summary>Error key indicating an invalid branch selection.</summary>
    public const string InvalidBranchSelection = "Organization:Messages:InvalidBranchSelection";

    /// <summary>Error key indicating an invalid or locked-out target user.</summary>
    public const string InvalidOrLockedTargetUser = "Organization:Messages:InvalidOrLockedTargetUser";

    /// <summary>Error key indicating a malformed <c>X-Branch-Id</c> header.</summary>
    public const string InvalidXBranchId = "Organization:Messages:InvalidXBranchId";

    /// <summary>Error key indicating organization management is forbidden.</summary>
    public const string OrganizationManagementIsNotAllowed = "Organization:Messages:OrganizationManagementIsNotAllowed";

    /// <summary>Error key indicating access to the requested organization scope is denied.</summary>
    public const string OrganizationScopeAccessIsDenied = "Organization:Messages:OrganizationScopeAccessIsDenied";

    /// <summary>Error key indicating a role assignment was not found.</summary>
    public const string RoleAssignmentWasNotFound = "Organization:Messages:RoleAssignmentWasNotFound";

    /// <summary>Error key indicating a duplicate role-branch assignment.</summary>
    public const string RoleBranchAssignmentAlreadyExists = "Organization:Messages:RoleBranchAssignmentAlreadyExists";

    /// <summary>Error key indicating a duplicate role-company assignment.</summary>
    public const string RoleCompanyAssignmentAlreadyExists = "Organization:Messages:RoleCompanyAssignmentAlreadyExists";

    /// <summary>Error key indicating a role was not found.</summary>
    public const string RoleWasNotFound = "Organization:Messages:RoleWasNotFound";

    /// <summary>Error key requiring another main branch before deleting the current one.</summary>
    public const string SelectAnotherMainBranchBeforeDeletingThisOne = "Organization:Messages:SelectAnotherMainBranchBeforeDeletingThisOne";

    /// <summary>Error key indicating the target user lacks access to the organization scope.</summary>
    public const string TargetUserDoesNotHaveAccessToThisOrganizationScope = "Organization:Messages:TargetUserDoesNotHaveAccessToThisOrganizationScope";

    /// <summary>Error key indicating a user was not found.</summary>
    public const string UserWasNotFound = "Organization:Messages:UserWasNotFound";

    /// <summary>Error key indicating a group identifier is required.</summary>
    public const string GroupIdIsRequired = "Organization:Messages:GroupIdIsRequired";

    /// <summary>Error key indicating an invalid branch definition.</summary>
    public const string InvalidBranch = "Organization:Messages:InvalidBranch";

    /// <summary>Error key indicating a user identifier is required.</summary>
    public const string UserIdIsRequired = "Organization:Messages:UserIdIsRequired";

    /// <summary>Error key indicating an invalid company membership.</summary>
    public const string InvalidMembership = "Organization:Messages:InvalidMembership";

    /// <summary>Error key indicating an invalid branch access mode.</summary>
    public const string InvalidAccessMode = "Organization:Messages:InvalidAccessMode";

    /// <summary>Error key indicating an invalid branch membership.</summary>
    public const string InvalidBranchMembership = "Organization:Messages:InvalidBranchMembership";

    /// <summary>Error key indicating code length must be between 1 and 50 characters.</summary>
    public const string CodeMustContain1To50Characters = "Organization:Messages:CodeMustContain1To50Characters";

    /// <summary>Error key indicating display name length must be between 1 and 250 characters.</summary>
    public const string DisplayNameMustContain1To250Characters = "Organization:Messages:DisplayNameMustContain1To250Characters";

    /// <summary>Error key indicating an invalid role assignment payload.</summary>
    public const string InvalidRoleAssignment = "Organization:Messages:InvalidRoleAssignment";

    /// <summary>Error key indicating invalid membership query parameters.</summary>
    public const string InvalidMembershipQuery = "Organization:Messages:InvalidMembershipQuery";

    /// <summary>Error key indicating an existing role assignment requires explicit update.</summary>
    public const string ExistingRoleRequiresExplicitUpdate = "Organization:Messages:ExistingRoleRequiresExplicitUpdate";

    /// <summary>Error key indicating an access preview token is required before updating membership.</summary>
    public const string AccessPreviewIsRequired = "Organization:Messages:AccessPreviewIsRequired";

    /// <summary>Error key indicating membership access changed concurrently since preview.</summary>
    public const string MembershipAccessHasChanged = "Organization:Messages:MembershipAccessHasChanged";
}
