# User-role access by company and branch (R / RC / RCB)

## Membership and permission grants are separate

| Membership source | Stored permission provider | Where it applies |
| --- | --- | --- |
| Ordinary Identity UserRole / configured global role-key source | R + exact RoleName | Everywhere, like direct U grants |
| RoleCompanyAssignment(UserId, RoleId, CompanyId) | RC + role/company key | That company and its branches |
| RoleBranchAssignment(UserId, RoleId, CompanyId, BranchId) | RCB + role/company/branch key | That exact branch only |

Both scoped access entities also retain `Id`, `IsActive`, and optional `ExpiresAtUtc`.
They have separate tables and unique user/role/scope indexes. A branch access row does
not require a company role access row and does not imply one. Neither row creates an
ordinary UserRole or grants organization membership. Scoped role reads check the user,
active company/branch ownership, user organization access, live active/unexpired role
access, and existing role before reading permission grants.

Example: Ahmed can be Accountant in company A and Sara Accountant only in company B's
branch B1, using the same role definition. Ahmed reads Accountant's RC grants for A;
Sara reads its RCB grants for B/B1. Neither consumes its R grants unless independently
assigned that ordinary global role. RC and RCB do not fall back to R or to each other.
A company access row permits consuming RC grants in the company's branches, but does
not permit consuming RCB grants without an exact RoleBranchAssignment row.

Company-wide operations/snapshots still require the user's AllBranches access. A user
with only selected-branch access can consume company RC grants in an accessible branch,
but cannot use them for a branchless company-wide operation.

## Opt-in and three independent role resolvers

```csharp
// Built-in Identity and its optional scoped-link deletion hook are explicit.
builder.Services.AddRamsha(r => r.AddIdentity().AddOrganizationIdentity().AddPermissions().AddOrganizationPermissions());
// Custom user system: register IUserFinder<Guid>/IRoleFinder<Guid> and use
// AddOrganization().AddPermissions().AddOrganizationPermissions() without either Identity call.
// Application-only hosts use AddOrganizationPermissions() plus their own persistence/APIs.
```

- Authorization retains `RolePermissionValueResolver` for R (global authenticated role
  claims by default, or a host-supplied `IRolePermissionKeyProvider`).
- Permissions.Organization adds `RoleCompanyPermissionValueResolver` (RC) and
  `RoleCompanyBranchPermissionValueResolver` (RCB), alongside UC and UCB.
- There is no separate Permissions/Identity bridge project. Without Organization use
  `AddIdentity().AddPermissionsWorkspace()`; Organization composition enables the existing
  modules directly. Global membership protection calls `IUserFinder<Guid>.HasRoleAsync`.
- OrganizationModule includes neutral role-assignment management with no separate module
  or activation flag. Permissions.Organization composes only OrganizationApplicationModule,
  leaving root/API/Persistence and middleware activation to the host, without depending on Identity.
  Organization.Identity adds only the built-in Identity role-deletion hook;
  it no longer supplies a permission resolver or a scoped role-key provider.
- `IScopedRoleAssignmentReader` supplies scoped company/branch memberships only and has
  empty defaults when Organization is absent; it does not wrap global membership.
- All six permission provider names are independent: U, R, RC, RCB, UC, UCB.
  `Providers = []` means all registered providers; `["R"]` means global role grants only,
  `["RC", "RCB"]` permits scoped role grants, and `["U"]` excludes every role resolver.
- Effective snapshots preload exact grant targets from each membership source before
  evaluating through the real checker. EffectiveRoles reports the deduplicated names;
  GrantedPermissions applies provider restrictions and exact scope. No scope is broadened
  by seeing the same role name in multiple sources.

## Keys and management

R keys remain exact RoleName (never RoleId). RC/RCB keys preserve the exact role name
inside a length-prefixed segment, avoiding ambiguity even for Unicode, pipes or colons:

```text
RC:  role:10:Accountant|company:<canonical-guid>
RCB: role:10:Accountant|company:<canonical-guid>|branch:<canonical-guid>
```

The length is the .NET UTF-16 string length. **Clients must not construct these keys.**
Use the existing target resolver with ProviderName RC/RCB, RoleId (preferred) or exact
RoleName, CompanyId, and BranchId for RCB. The backend validates ownership and returns
ProviderKey for the existing permission editor/update endpoints. The codec rejects
extra segments, noncanonical GUIDs/length prefixes and provider/key-shape mismatches.

The role assignment API remains the unified use case for assigning a user a role:
`/api/organization/role-assignments`. Omitting BranchId routes to RoleCompanyAssignment;
providing it routes to RoleBranchAssignment. GET returns only the selected table's exact
scope. Create/update/delete retain authorization, target access validation, duplicate
prevention, activation/expiry and commit-aware audit/revision/cache invalidation.
The assignment DTO/service/controller are still used; they are not compatibility shells.

Shared scoped role grant edits require authorized management of the corresponding
company or branch. Delegated managers cannot grant unheld or reserved permissions;
new permission grants to one's own scoped role are rejected. Role access activation
cannot be used to assign a role to oneself or bypass the grant delegation ceiling.
Existing stale grants/access can still be revoked without pretending membership exists.
R grant writes retain global authority and global self-escalation checks.

Role permission grants are not maintained automatically when a role is renamed or
deleted. The R/RC/RCB rows remain stored under their original exact-name keys; no
permission maintenance service or Permissions-specific RoleManager is installed.
Review/revoke/regrant these rows explicitly through trusted application operations.
**Reusing an old role name can reactivate surviving grants** for that name and scope;
clean them up before reuse if that authority is not intended.

Organization still owns removal of **both** user-role access tables on Identity role
deletion, without requiring Permissions. This cleanup uses Identity's existing optional
deletion hook and joins the owning transaction; rollback preserves roles and access.
It does not delete permission grants or emit grant-maintenance audit/revision events.

## Breaking storage upgrade (application-owned migration)

No migration is generated, applied, or seeded automatically by Ramsha. Keep independent
AppIdentityDbContext, AppOrganizationDbContext and AppPermissionsDbContext. Applications
replacing IOrganizationDbContext must expose RoleCompanyAssignments and RoleBranchAssignments.

Review and implement the data migration in the owning application:

1. Create RoleCompanyAssignments and RoleBranchAssignments with the new mappings/indexes/FKs.
2. Copy each old OrganizationRoleAssignments row with BranchId NULL to RoleCompanyAssignments;
   copy each non-null BranchId row to RoleBranchAssignments. Preserve Id, UserId, RoleId,
   CompanyId, IsActive and ExpiresAtUtc; preserve BranchId in the branch table. ScopeKey
   is no longer needed. Validate branch ownership and resolve duplicates before copying.
3. Review legacy R grants formerly consumed by scoped assignments. They are **not**
   automatically converted or copied. Create intentional RC/RCB grants for the appropriate
   role/scope through the canonical backend codec/management flow. Keep genuine global R
   grants unchanged. A blind move or copy could broaden/revoke authority unintentionally.
4. Verify migrated memberships, grants, expiry, rollback, provider allowlists and independent
   ordinary UserRole behavior before dropping the legacy table. Retain historical audit
   records; do not rewrite them as if RC/RCB existed previously.

The old OrganizationRoleAssignment entity, ScopeKey uniqueness workaround, same-R scoped
resolver and IScopedRolePermissionKeyProvider are removed. No alias or legacy runtime
fallback continues consuming old scoped grants.


### Assignment naming upgrade

The company and branch entities are now `RoleCompanyAssignment` and
`RoleBranchAssignment`; their DbSet properties and default table names are
`RoleCompanyAssignments` and `RoleBranchAssignments`. Remove the former separate
role-management module/builder activation from application setup; Organization registers
the service and endpoints directly.

If an application has already deployed the former access-named tables, review an explicit
table/index/constraint rename in its own migration (or override the table mapping after
`ConfigureOrganization` to preserve deployed physical names). Preserve all existing IDs,
UserId/RoleId/scope, activation and expiry data; do not drop/recreate or copy grants merely
for this rename. No compatibility CLR aliases, automatic migration or data conversion is
provided. Ordinary UserCompanyAccess/UserBranchAccess and global UserRole are unchanged.
