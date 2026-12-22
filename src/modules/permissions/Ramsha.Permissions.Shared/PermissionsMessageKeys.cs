namespace Ramsha.Permissions.Shared;

/// <summary>
/// Localization keys for validation and authorization messages emitted by the permissions module.
/// </summary>
public static class PermissionsMessageKeys
{
    /// <summary>Error key for invalid permission policy settings.</summary>
    public const string InvalidPolicySetting = "Permissions:Messages:InvalidPolicySetting";

    /// <summary>Error key requiring global permission management to modify policy settings.</summary>
    public const string PolicyRequiresGlobalManagement = "Permissions:Messages:PolicyRequiresGlobalManagement";

    /// <summary>Error key indicating provider management is disabled by policy.</summary>
    public const string ProviderManagementDisabled = "Permissions:Messages:ProviderManagementDisabled";

    /// <summary>Error key for invalid branch override values.</summary>
    public const string InvalidBranchOverride = "Permissions:Messages:InvalidBranchOverride";

    /// <summary>Error key requiring company ID when requesting branch-scoped effective permissions.</summary>
    public const string ACompanyMustBeSpecifiedWhenRequestingBranchScopedEffective = "Permissions:Messages:ACompanyMustBeSpecifiedWhenRequestingBranchScopedEffective";

    /// <summary>Error key requiring a registered provider name and non-empty key.</summary>
    public const string ARegisteredProviderAndNonEmptyProviderKeyAreRequired = "Permissions:Messages:ARegisteredProviderAndNonEmptyProviderKeyAreRequired";

    /// <summary>Error key indicating the caller's account is inactive or locked.</summary>
    public const string AccountIsInactiveOrLocked = "Permissions:Messages:AccountIsInactiveOrLocked";

    /// <summary>Error key indicating authentication is required.</summary>
    public const string AuthenticationIsRequired = "Permissions:Messages:AuthenticationIsRequired";

    /// <summary>Error key requiring branch ID for provider <c>UCB</c>.</summary>
    public const string BranchIdIsRequiredForProviderUCB = "Permissions:Messages:BranchIdIsRequiredForProviderUCB";

    /// <summary>Error key requiring branch ID to be omitted for provider <c>UC</c>.</summary>
    public const string BranchIdMustBeOmittedForProviderUCCompanyAndAll = "Permissions:Messages:BranchIdMustBeOmittedForProviderUCCompanyAndAll";

    /// <summary>Error key indicating a branch was not found, is inactive, or belongs to another company.</summary>
    public const string BranchWasNotFoundIsInactiveOrDoesNotBelong = "Permissions:Messages:BranchWasNotFoundIsInactiveOrDoesNotBelong";

    /// <summary>Error key rejecting new grants to a locked user.</summary>
    public const string CannotAddNewGrantsToALockedUserExistingGrants = "Permissions:Messages:CannotAddNewGrantsToALockedUserExistingGrants";

    /// <summary>Error key rejecting grants added to the actor's own scoped role.</summary>
    public const string CannotAddPermissionsToYourOwnScopedRoleAccess = "Permissions:Messages:CannotAddPermissionsToYourOwnScopedRoleAccess";

    /// <summary>Error key rejecting grants added to a role assigned to the actor.</summary>
    public const string CannotGrantToARoleCurrentlyAssignedToYourOwn = "Permissions:Messages:CannotGrantToARoleCurrentlyAssignedToYourOwn";

    /// <summary>Error key denying management access for the target scope.</summary>
    public const string CannotManageThisScope = "Permissions:Messages:CannotManageThisScope";

    /// <summary>Error key denying read access for the target scope.</summary>
    public const string CannotReadThisScope = "Permissions:Messages:CannotReadThisScope";

    /// <summary>Error key requiring a company identifier.</summary>
    public const string CompanyIdIsRequired = "Permissions:Messages:CompanyIdIsRequired";

    /// <summary>Error key requiring company ID for provider <c>UC</c>.</summary>
    public const string CompanyIdIsRequiredForProviderUC = "Permissions:Messages:CompanyIdIsRequiredForProviderUC";

    /// <summary>Error key requiring company ID for provider <c>UCB</c>.</summary>
    public const string CompanyIdIsRequiredForProviderUCB = "Permissions:Messages:CompanyIdIsRequiredForProviderUCB";

    /// <summary>Error key indicating the company is inactive or missing.</summary>
    public const string CompanyIsInactiveOrMissing = "Permissions:Messages:CompanyIsInactiveOrMissing";

    /// <summary>Error key indicating the company was not found or is inactive.</summary>
    public const string CompanyWasNotFoundOrIsInactive = "Permissions:Messages:CompanyWasNotFoundOrIsInactive";

    /// <summary>Error key indicating a delegation limit violation.</summary>
    public const string DelegationLimitExceededYouCannotGrantBecauseYouDoNot = "Permissions:Messages:DelegationLimitExceededYouCannotGrantBecauseYouDoNot";

    /// <summary>Error key indicating a duplicate permission name in a batch request.</summary>
    public const string DuplicatePermission = "Permissions:Messages:DuplicatePermission";

    /// <summary>Error key requiring a non-empty permission name for every entry.</summary>
    public const string EveryPermissionMustHaveAName = "Permissions:Messages:EveryPermissionMustHaveAName";

    /// <summary>Error key requiring global authority to modify <c>U</c> grants.</summary>
    public const string GlobalUserUDirectGrantsRequireGlobalPermissionManagementAuthority = "Permissions:Messages:GlobalUserUDirectGrantsRequireGlobalPermissionManagementAuthority";

    /// <summary>Error key for invalid branch or branch ownership.</summary>
    public const string InvalidBranchOrBranchOwnership = "Permissions:Messages:InvalidBranchOrBranchOwnership";

    /// <summary>Error key for invalid branch ownership or inactive branch.</summary>
    public const string InvalidBranchOwnershipOrInactiveBranch = "Permissions:Messages:InvalidBranchOwnershipOrInactiveBranch";

    /// <summary>Error key for invalid organization identifier.</summary>
    public const string InvalidOrganizationIdentifier = "Permissions:Messages:InvalidOrganizationIdentifier";

    /// <summary>Error key for invalid organization scope HTTP header.</summary>
    public const string InvalidOrganizationScopeHeader = "Permissions:Messages:InvalidOrganizationScopeHeader";

    /// <summary>Error key for malformed <c>RCB</c> provider key.</summary>
    public const string InvalidRCBKey = "Permissions:Messages:InvalidRCBKey";

    /// <summary>Error key for malformed <c>RC</c> provider key.</summary>
    public const string InvalidRCKey = "Permissions:Messages:InvalidRCKey";

    /// <summary>Error key for malformed <c>UCB</c> provider key.</summary>
    public const string InvalidUCBProviderKeyFormatResolveTheTargetThroughThe = "Permissions:Messages:InvalidUCBProviderKeyFormatResolveTheTargetThroughThe";

    /// <summary>Error key for malformed <c>UC</c> provider key.</summary>
    public const string InvalidUCProviderKeyFormatResolveTheTargetThroughThe = "Permissions:Messages:InvalidUCProviderKeyFormatResolveTheTargetThroughThe";

    /// <summary>Error key for malformed <c>U</c> provider key.</summary>
    public const string InvalidUserProviderKeyExpectedAValidNonEmptyUser = "Permissions:Messages:InvalidUserProviderKeyExpectedAValidNonEmptyUser";

    /// <summary>Error key requiring global management authority for custom providers.</summary>
    public const string ManagingProviderRequiresGlobalPermissionManagementAuthority = "Permissions:Messages:ManagingProviderRequiresGlobalPermissionManagementAuthority";

    /// <summary>Error key indicating an unknown permission name.</summary>
    public const string NoPermissionExistsWithThisName = "Permissions:Messages:NoPermissionExistsWithThisName";

    /// <summary>Error key indicating organization management is forbidden.</summary>
    public const string OrganizationManagementIsNotAllowed = "Permissions:Messages:OrganizationManagementIsNotAllowed";

    /// <summary>Error key denying access to permission audit logs.</summary>
    public const string PermissionAuditAccessIsDenied = "Permissions:Messages:PermissionAuditAccessIsDenied";

    /// <summary>Error key indicating admin permission bootstrap failed.</summary>
    public const string PermissionBootstrapFailed = "Permissions:Messages:PermissionBootstrapFailed";

    /// <summary>Error key indicating a permission may only be delegated by a global administrator.</summary>
    public const string PermissionCanOnlyBeDelegatedByAGlobalPermissionAdministrator = "Permissions:Messages:PermissionCanOnlyBeDelegatedByAGlobalPermissionAdministrator";

    /// <summary>Error key indicating a permission is not supported for the specified provider.</summary>
    public const string PermissionIsNotAvailableForProvider = "Permissions:Messages:PermissionIsNotAvailableForProvider";

    /// <summary>Error key indicating permission management authorization is not configured.</summary>
    public const string PermissionManagementAuthorizationIsNotConfigured = "Permissions:Messages:PermissionManagementAuthorizationIsNotConfigured";

    /// <summary>Error key denying permission management for the requested target.</summary>
    public const string PermissionManagementIsNotAllowedForThisTarget = "Permissions:Messages:PermissionManagementIsNotAllowedForThisTarget";

    /// <summary>Error key requiring provider name and key.</summary>
    public const string ProviderNameAndKeyAreRequired = "Permissions:Messages:ProviderNameAndKeyAreRequired";

    /// <summary>Error key requiring provider name and provider key.</summary>
    public const string ProviderNameAndProviderKeyAreRequired = "Permissions:Messages:ProviderNameAndProviderKeyAreRequired";

    /// <summary>Error key describing required scope parameters for <c>RC</c> and <c>RCB</c>.</summary>
    public const string RCRequiresACompanyRCBRequiresACompanyAndExact = "Permissions:Messages:RCRequiresACompanyRCBRequiresACompanyAndExact";

    /// <summary>Error key requiring role ID or role name for provider <c>R</c>.</summary>
    public const string RoleIdPreferredOrRoleNameIsRequiredForProviderR = "Permissions:Messages:RoleIdPreferredOrRoleNameIsRequiredForProviderR";

    /// <summary>Error key indicating a role was not found (with name parameter).</summary>
    public const string RoleWasNotFound = "Permissions:Messages:RoleWasNotFound";

    /// <summary>Error key indicating a role was not found.</summary>
    public const string RoleWasNotFound2 = "Permissions:Messages:RoleWasNotFound2";

    /// <summary>Error key rejecting global self-escalation.</summary>
    public const string SelfEscalationIsNotAllowedYouCannotGrantGlobalPermissions = "Permissions:Messages:SelfEscalationIsNotAllowedYouCannotGrantGlobalPermissions";

    /// <summary>Error key rejecting scoped self-escalation.</summary>
    public const string SelfEscalationIsNotAllowedYouCannotGrantScopedPermissions = "Permissions:Messages:SelfEscalationIsNotAllowedYouCannotGrantScopedPermissions";

    /// <summary>Error key enforcing batch size bounds (1–1000 permissions).</summary>
    public const string SendBetween1And1000Permissions = "Permissions:Messages:SendBetween1And1000Permissions";

    /// <summary>Error key requiring global authority to modify shared <c>R</c> role grants.</summary>
    public const string SharedRoleRPermissionGrantsRequireGlobalPermissionManagementAuthority = "Permissions:Messages:SharedRoleRPermissionGrantsRequireGlobalPermissionManagementAuthority";

    /// <summary>Error key indicating the target branch is missing, inactive, or mismatched.</summary>
    public const string TargetBranchWasNotFoundIsInactiveOrDoesNot = "Permissions:Messages:TargetBranchWasNotFoundIsInactiveOrDoesNot";

    /// <summary>Error key indicating the target company is missing or inactive.</summary>
    public const string TargetCompanyWasNotFoundOrIsInactive = "Permissions:Messages:TargetCompanyWasNotFoundOrIsInactive";

    /// <summary>Error key indicating the target user lacks scope access.</summary>
    public const string TargetUserDoesNotHaveAccessToThisScopeExisting = "Permissions:Messages:TargetUserDoesNotHaveAccessToThisScopeExisting";

    /// <summary>Error key indicating the target user was not found.</summary>
    public const string TargetUserWasNotFound = "Permissions:Messages:TargetUserWasNotFound";

    /// <summary>Error key indicating an unknown permission provider code.</summary>
    public const string UnknownPermissionProvider = "Permissions:Messages:UnknownPermissionProvider";

    /// <summary>Error key indicating an unsupported permission management operation.</summary>
    public const string UnsupportedPermissionManagementOperation = "Permissions:Messages:UnsupportedPermissionManagementOperation";

    /// <summary>Error key indicating an unsupported permission provider code.</summary>
    public const string UnsupportedPermissionProvider = "Permissions:Messages:UnsupportedPermissionProvider";

    /// <summary>Error key requiring user ID for provider <c>U</c>.</summary>
    public const string UserIdIsRequiredForProviderU = "Permissions:Messages:UserIdIsRequiredForProviderU";

    /// <summary>Error key requiring user ID for provider <c>UC</c>.</summary>
    public const string UserIdIsRequiredForProviderUC = "Permissions:Messages:UserIdIsRequiredForProviderUC";

    /// <summary>Error key requiring user ID for provider <c>UCB</c>.</summary>
    public const string UserIdIsRequiredForProviderUCB = "Permissions:Messages:UserIdIsRequiredForProviderUCB";

    /// <summary>Error key indicating a user was not found.</summary>
    public const string UserWasNotFound = "Permissions:Messages:UserWasNotFound";

    /// <summary>Error key rejecting self-assignment of scoped roles.</summary>
    public const string YouCannotAssignOrActivateARoleForYourOwn = "Permissions:Messages:YouCannotAssignOrActivateARoleForYourOwn";

    /// <summary>Error key denying access to the requested company or branch.</summary>
    public const string YouDoNotHaveAccessToTheRequestedCompanyOr = "Permissions:Messages:YouDoNotHaveAccessToTheRequestedCompanyOr";

    /// <summary>Error key denying scope access for role assignment management.</summary>
    public const string YouDoNotHaveOrganizationScopeAccessToManageRole = "Permissions:Messages:YouDoNotHaveOrganizationScopeAccessToManageRole";

    /// <summary>Error key denying permission management access in the scope.</summary>
    public const string YouDoNotHavePermissionManagementAccessInThisScope = "Permissions:Messages:YouDoNotHavePermissionManagementAccessInThisScope";

    /// <summary>Error key denying access to the permissions workspace.</summary>
    public const string YouDoNotHavePermissionToAccessThePermissionsWorkspace = "Permissions:Messages:YouDoNotHavePermissionToAccessThePermissionsWorkspace";

    /// <summary>Error key denying scoped role assignment management.</summary>
    public const string YouDoNotHavePermissionToManageScopedRoleAssignments = "Permissions:Messages:YouDoNotHavePermissionToManageScopedRoleAssignments";

    /// <summary>Error key denying read access to global <c>U</c> grants.</summary>
    public const string YouDoNotHavePermissionToReadGlobalUserU = "Permissions:Messages:YouDoNotHavePermissionToReadGlobalUserU";

    /// <summary>Error key denying read access to grants in the scope.</summary>
    public const string YouDoNotHavePermissionToReadGrantsInThis = "Permissions:Messages:YouDoNotHavePermissionToReadGrantsInThis";

    /// <summary>Error key denying read access to shared <c>R</c> role grants.</summary>
    public const string YouDoNotHavePermissionToReadSharedRoleR = "Permissions:Messages:YouDoNotHavePermissionToReadSharedRoleR";

    /// <summary>Error key denying access to branch target listings.</summary>
    public const string YouDoNotHavePermissionToViewBranchesForPermission = "Permissions:Messages:YouDoNotHavePermissionToViewBranchesForPermission";

    /// <summary>Error key denying access to the permission catalog.</summary>
    public const string YouDoNotHavePermissionToViewThePermissionCatalog = "Permissions:Messages:YouDoNotHavePermissionToViewThePermissionCatalog";

    /// <summary>Error key indicating the actor's account is inactive or locked.</summary>
    public const string YourAccountIsInactiveOrLocked = "Permissions:Messages:YourAccountIsInactiveOrLocked";
}
