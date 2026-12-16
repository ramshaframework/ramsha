# Access hub and user-directory queries

See [delegated Organization administration](organization-delegated-administration.md) for exact-scope authorization and optional branch-aware membership pickers. All-company access hub reads remain global administrative reads.

These are additive reads. They do not create memberships, change roles, or generate/apply migrations.
Existing management routes and authorization policies are unchanged.

## Common page shape

New pages use `PagedResultDto<T>`:

```json
{ "totalCount": 42, "pageNumber": 1, "pageSize": 25, "items": [] }
```

Filters apply **before** count and paging. Page size defaults to 25 and clamps to 1–100.
Page numbers below one normalize to one; very large page numbers clamp to `int.MaxValue / 100`
to avoid offset overflow. Empty and out-of-range pages retain the filtered total.
Ordering is stable and includes a unique ID tie-breaker.

Organization reads return DTOs directly like the existing Organization controllers. Identity
uses the existing `RamshaResult` → action-result convention (the success body is the value,
not a newly introduced result envelope). All these controllers retain `no-store` responses.

## Organization access directory

Policy on both routes: `OrganizationPermissions.Access.Default`. The same check runs inside
`OrganizationAccessService`, including direct non-HTTP calls. These are administrative reads,
not the current user's accessible-company picker. Global authority is required by the default
organization authorizer; a custom delegated authorizer must authorize all-company visibility.

### GET `/api/organization/organizationAccess/users`

Query: `search`, `hasGlobalAccess`, `companyId`, `pageNumber`, `pageSize` (all optional).

Items contain `userId`, `userName`, `email`, `isLockedOut`, `hasGlobalAccess`, `companyCount`,
`activeScopedRoleCount`, `accessVersion`.

- Starts from the user directory, so users without any membership and global-only users are included.
- `companyId` filters **explicit** company membership. Global access alone is not a membership.
- Search uses normalized username/email, case-insensitively through the built-in Identity finder.
- Counts and versions describe the user's full access, not only the company used as a directory filter.
- CompanyCount counts explicit membership rows, including inactive companies.
- ActiveScopedRoleCount counts active company + branch assignments whose expiry is absent or strictly
  later than the captured UTC instant. It is a row count, not a count of distinct role definitions,
  and is not a guarantee of effective access through an active company/branch/membership.

### GET `/api/organization/organizationAccess/users/{userId:guid}`

Returns 404 for a missing Identity user. Includes the identity fields, `hasGlobalAccess`,
`accessVersion`, `companies`, and `scopedRoles`.

`companies` contains only explicit memberships:

```text
companyId, companyCode, companyDisplayName, companyIsActive, branchAccessMode,
branches: [{ id, code, displayName, isActive }]
```

Branches are explicit selected-branch access rows (including inactive branches); an empty list
with AllBranches is not "no access" and does not expand into a redundant list of all branches.

`scopedRoles` contains **all retained assignments across all companies**, including inactive,
expired, branch-level and assignments whose explicit membership has been removed:

```text
id, userId, roleId, roleName, companyId, companyCode, companyDisplayName,
branchId, branchCode, branchDisplayName, isActive, expiresAtUtc
```

Branch fields are null for company-level assignments. Enrichment is nullable where the backing
user/role/company/branch has disappeared; rows are not silently discarded because Identity lookup
failed. Membership companies are subject to the existing Organization foreign keys.

### Access version

Uppercase SHA-256 over a canonically ordered UTF-8 representation, following the existing
CompanyMembershipService token convention. The user-wide version covers global access, membership
modes, explicit branch IDs, and stored scoped role assignment state/expiry. Summary/detail use
identical input and produce the same token absent concurrent changes. UTC passage alone does not
change the token; consumers must still consider expiry timestamps.

This is a new **aggregate read fingerprint**, not a replacement for a company-specific
`ExpectedAccessVersion` returned by membership preview. The existing company preview/update hash
is unchanged. User/role labels and company activation are not part of this access-row token.
Reads are not a cross-database transactional snapshot or a new conditional-write API.

## Scoped role assignment query

### GET `/api/organization/role-assignments/query`

Policy: `OrganizationPermissions.RoleAssignments.Default`, checked at HTTP and application layers.

All filters optional:

```text
userId, companyId, branchId, roleId,
includeBranchAssignments=true, isActive, includeExpired=true,
pageNumber=1, pageSize=25
```

- No branchId + includeBranchAssignments=true: both company and branch assignments.
- No branchId + includeBranchAssignments=false: company assignments only.
- With branchId: exact branch assignments only, regardless of includeBranchAssignments.
- isActive filters the stored flag, independently of expiration.
- includeExpired=false excludes expiry <= captured UTC now, without implicitly excluding inactive rows.

Items:

```text
id, userId, userName, userEmail, roleId, roleName,
companyId, companyCode, companyDisplayName,
branchId, branchCode, branchDisplayName,
isActive, expiresAtUtc, isEffective
```

`isEffective = isActive && (expiresAtUtc == null || expiresAtUtc > utcNow)`, per this API's
assignment-lifecycle definition. It does not additionally assert scope access or grant evaluation.

The original GET `/api/organization/role-assignments?userId=...&companyId=...&branchId=...`
still returns the original array and retains its exact-scope semantics (null branch = company only).

## Identity directory

### GET `/api/identity/users/query`

Also available under the default controller route `/api/users/query`. The latter follows the
existing controller convention; the former is an explicit additive action route requested by ERP.
Existing `/api/users` GET/CRUD routes are not renamed. Hosts can retain their own route conventions.

Policy: existing `IdentityPermissions.Users.Default`.

Query: `search`, `isLockedOut`, `emailConfirmed`, `role`, `pageNumber`, `pageSize`.

- Search matches normalized username/email and uppercased phone number; whitespace-only search is unfiltered.
- Role filters global Identity role names, using normalized names. Unknown role produces an empty page.
- IsLockedOut uses `LockoutEnabled && LockoutEnd.HasValue && LockoutEnd > DateTimeOffset.UtcNow`.
- Filters combine with AND. Search matches any of the three fields.

The existing `RamshaIdentityUserDto` adds `isLockedOut` and `roles` (global role-name array).
Both the legacy list (still an array) and single-user read are enriched, as is the new page.
Passwords, claims, security stamps and tokens are not added to responses.

## Data access and customization

Organization does not depend on Identity entities or a shared Identity/Organization DbContext.
It uses the existing `IUserFinder<Guid>`/`IRoleFinder<Guid>` abstractions, not an HTTP fan-out:

- `IUserFinder<TId>.QueryAsync` adds trusted count/page support with optional include/exclude ID sets.
  The built-in Identity finder filters/counts/pages in its own database. The no-user fallback returns
  an empty page. Existing custom finder implementations still compile, but must implement the new
  capability to support this directory (the default interface implementation throws NotSupported).
- Organization resolves company/global directory filters as candidate ID sets. This supports split
  databases and avoids materializing the full Identity user catalog, but very large candidate sets
  cross the module boundary; a host-specific reader is advisable for extreme directory sizes.
- Aggregate details bulk-read access and assignments, then batch-enrich related metadata. Query count
  does not grow per company. Built-in finder batches are fixed-size for large detail role-ID sets.
- Assignment count/page executes as a database UNION ALL across the two assignment tables through
  `IOrganizationRoleAssignmentQueryReader`, registered against replaceable `IOrganizationDbContext`.
- Identity's default repository loads global roles with one batched UserRoles/ Roles join, not
  UserManager.GetRolesAsync per user. Custom repositories can override `GetRoleNamesAsync` and
  `QueryDirectoryAsync`. Existing repositories retain empty role enrichment until they implement
  the new capability; new page queries explicitly require directory support.
- On providers with native DateTimeOffset comparison, lockout filtering executes entirely in SQL.
  SQLite's native DateTimeOffset comparison limitation is handled by one extra bulk read of filtered
  candidate lockout metadata; matching IDs are applied before database count/page. No schema changes
  or migrations are introduced for this provider fallback.
- The generic Identity facade/alias forwards QueryAsync, preserving custom entity/DTO/key selection.
  Existing custom service implementations remain source-compatible via default interface methods;
  they must implement/forward the new query operations when exposing them.

Regression tests cover SQLite reads, legacy list semantics, filtered totals/pages, global-only users,
retained/expired/inactive assignments, access-version consistency/change, policy denial and bounded
query count/batched role joins. Run with the .NET 10 SDK; syntax checks alone do not verify EF SQL translation.
