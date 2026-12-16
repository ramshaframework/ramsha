# Delegated Organization administration

Organization now supports exact-company/exact-branch administrators without treating organization
membership as administrative authority. Existing routes, permission names, response DTOs and direct-U
administrators remain supported. There are no generated/applied migrations or grant backfills.

## Provider matrix

| Permissions | Eligible providers |
| --- | --- |
| companies:create, companies:setActive, companies:assignGroup | U |
| companyGroups and all its children | U |
| access:manageGlobal | U |
| companies:update, companies:createBranch | U, RC, UC |
| companies (read), companies:updateBranch, companies:setBranchActive, companies:deleteBranch, companies:setMainBranch | U, RC, UC, RCB, UCB |
| access, access:manage, roleAssignments, roleAssignments:manage | U, RC, UC, RCB, UCB |

Names above have the `organization:` prefix. Global Identity R roles are deliberately not added.
A branch-capable definition does not authorize company-wide operations through an RCB/UCB grant.
Grant eligibility and authorization of a particular resource remain separate.

## Exact resource authorization

`OrganizationScopeManagementAuthorizer` is shared by the default Application authorizer and the
Permissions.Organization adapter. It checks the authenticated actor's live user/lockout state:

1. A direct U grant of the **exact requested Organization permission** retains global management
   of that capability, without requiring organization membership. It is not a grant of every other
   Organization permission.
2. Global-only permissions cannot be satisfied through any scoped provider, even if historical
   ineligible rows exist.
3. Otherwise, an actual companyId is required. A company-wide operation requires AllBranches access
   to that active company. A branch operation requires access to that active, company-owned branch.
4. The exact permission is evaluated in a temporary `ICurrentOrganization.Change(companyId, branchId)`
   scope and the original context is restored even when evaluation throws.

`GlobalOrganizationAccess` satisfies organization access, **never permission ownership**. Headers are
not the authorization resource. Role-assignment PUT/DELETE keep resolving CompanyId/BranchId from the
persisted assignment before authorizing. Branch body IDs and selected membership additions are checked
individually. Moving the main-branch flag authorizes each old main branch that would be modified too.
Delegates cannot reactivate scopes which their live access validator considers inactive; a direct-U
administrator can perform reactivation/cleanup.

No-target/all-company reads (companies catalog, access 360 list/detail, and role-assignment queries
without an explicit company) remain global administrative operations. Scoped callers must use the
existing myOrganizationAccess pickers and explicit company/branch query parameters. A scope header
does not turn an unbounded read into a bounded one.

The Permissions bridge preserves the pre-existing Permissions workspace role-management pathway
(`permissions:manageGlobal`, scoped role-management/delegation permissions). It does not extend that
legacy exception to company/access/group operations. It also recognizes the new scoped
`organization:roleAssignments:manage` in role-assignment authorization while retaining self-escalation
prevention and role grant ceilings. A direct U grant of that exact Organization capability is treated
as global role-assignment administration, not as global permission-editing authority.

## HTTP policy gates

Existing named `[Authorize(Policy = ...)]` metadata and authenticated controller gates are retained.
For delegated capabilities only, default named HTTP policies are coarse authenticated gates: static
middleware runs before MVC binds the authoritative request body or looks up a stored assignment.
**The application-service check is the mandatory resource authorization boundary.** Explicit named
host policies are not replaced and remain additional requirements. Global-only default policies still
use their normal U-only permission checks.

Custom service implementations/replacements must preserve `IOrganizationManagementAuthorizer` calls.
Do not reuse a coarse HTTP policy as a complete authorization decision outside these service methods.
This matches the existing target-aware approach of permission/role-assignment management. Custom host
policies doing permission evaluation must also account for the actual target rather than rely solely
on ambient scope headers.

The legacy two-argument Application authorizer constructor is retained for global-only direct callers;
scoped operations require the fully registered shared authorizer (it fails closed without that dependency).

## Branch membership reads

Existing company-wide methods still require company authority. Additive optional query parameter
`branchId` is supported on:

```http
GET /api/organization/companies/{companyId}/members/candidates?branchId=...
GET /api/organization/companies/{companyId}/members/branches?branchId=...
GET /api/organization/companies/{companyId}/members/{userId}?branchId=...
GET /api/organization/companies/{companyId}/roles?branchId=...
```

The members page and role-members page already support branchId and now authorize that actual branch.
When the caller can read only the requested branch, returned member `branches` and `roles` are restricted
to explicit rows of that branch (company-level role assignments and other branches are omitted).
Company-level/global readers retain the original full member projection, even with a branch filter.
Branch details require a connection to that branch (selected access, AllBranches membership, or a
retained branch assignment); an arbitrary unrelated known user cannot be enumerated as a branch member.

No DTO fields are renamed. `branchAccessMode=AllBranches` with an empty explicit branch list retains
its established meaning. Branch view roles are not a complete effective-permissions calculation and
must not be rendered as all of the user's company role assignments.

Candidates and shared role-definition pickers use neutral directory finders, not identity:users or
identity:roles administrative permissions. Internal/customer/supplier classification remains deferred.

## Branch membership writes

Existing POST `/api/organization/companies/{companyId}/members` supports delegated additions:

```json
{
  "userId": "TARGET_USER_GUID",
  "branchAccessMode": 1,
  "branchIds": ["AUTHORIZED_BRANCH_GUID"],
  "roles": []
}
```

A nonempty SelectedBranches request authorizes Access.Manage for **every added branch**. Each supplied
role also requires RoleAssignments.Manage for its own company/branch target and the existing role
policy/target validation. The operation adds rows, preserves other branch access and role assignments,
and never downgrades/promotes an existing membership mode. Existing AllBranches stays AllBranches.
The added in-process `AddBranchAccessAsync` contract supports this without exposing a destructive
company-wide setter to branch-only callers.

AllBranches requests, empty-branch company additions, company membership replacement/preview and
company membership DELETE remain company-wide operations requiring AllBranches + permission (or U).
The existing PUT organizationAccess company setter stays company-wide, even when its body contains
only one branch. There is no new branch-removal operation hidden inside an additive request.
Atomic rollback, revision/cache notifications and the prohibition on silently reactivating old role
assignments are retained. The existing company-specific preview token and user-wide read fingerprint
remain separate. Granting access can restore retained permissions/roles; Access.Manage is therefore a
security-sensitive capability, not a harmless directory-maintenance right.

Custom `IOrganizationAccessService` implementations used by CompanyMembershipService must implement
`AddBranchAccessAsync` to support branch-only delegates. Its default implementation throws NotSupported;
CompanyMembershipService can use the legacy setter only after separately authorizing full-company
Access.Manage, preserving the global/company-admin path without unsafe branch fallback. New branch-picker query methods use
similar safe default interface methods to preserve source compatibility of custom services.

## Verification

Added tests cover provider eligibility, reserved global capabilities, direct-U behavior, live lockout,
organization-access-without-permission rejection, scope spoofing/restoration, AllBranches requirements,
additive branch membership preservation, branch-limited member projections and authorization from
persisted role-assignment targets. Syntax/whitespace checks do not replace compiling/running the .NET
regression suite; the workspace does not have a .NET SDK.
