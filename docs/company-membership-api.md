# Company membership APIs and ERP integration

## Model and compatibility

Membership is explicit company access, not a new database entity. The existing
`UserCompanyAccess`, `UserBranchAccess`, `RoleCompanyAssignment`, and
`RoleBranchAssignment` remain the only sources of truth. No table or migration
has been added. Old service methods, constructors, namespaces and routes remain.

New services in `Ramsha.Organization.Contracts`:

- `ICompanyMembershipQueryService`: paged member reads, member detail, candidate user
  picker and company branch options.
- `ICompanyMembershipService`: additive onboarding, explicit access replacement
  with preview, and explicit membership removal.
- `ICompanyRoleQueryService`: shared role definition search and exact-scope member reads.

Registration follows `AddOrganization()`. User/role metadata uses `IUserFinder<Guid>`
and `IRoleFinder<Guid>` with bulk lookups. `AddOrganizationIdentity()` supplies the
Identity adapters; other applications can supply their own. There is no Identity
assembly dependency in Organization.Application or Persistence.

Public responses use `CompanyMemberUserDto` and `CompanyRoleOptionDto`, both declared
in Organization.Contracts. Application maps the internal `UserInfo<Guid>` /
`RoleInfo<Guid>` finder models into these DTOs. Domain finder models are never
exposed by membership contracts or controllers; existing JSON field names are unchanged.

`ICompanyMembershipReader` in Domain is the replaceable database paging boundary.
The EF implementation resolves `IOrganizationDbContext`, honoring an application's
replacement context. Count, filters, stable ordering and paging run in SQL; metadata
is enriched only for the returned page, sequentially in batches, not per user.

## Endpoints

All paths below start with `/api/organization/companies/{companyId}`.
These are management endpoints, not company-context/header-selected business endpoints.
The route company is the target.

| Method | Path | Purpose |
|---|---|---|
| GET | `/members?pageNumber=1&pageSize=25` | Explicit company memberships |
| GET | `/members/{userId}` | User access and retained role assignments in this company |
| GET | `/members/candidates?search=ahmed&take=25` | Bounded global directory picker for adding existing users |
| GET | `/members/branches` | This company's branch options, including inactive flags |
| POST | `/members` | Add/expand access and add missing role assignments |
| POST | `/members/{userId}/access/preview` | Validate proposed access and return snapshot/impact |
| PUT | `/members/{userId}/access` | Explicitly replace access, with expected snapshot version |
| DELETE | `/members/{userId}` | Remove explicit company access only |
| GET | `/roles?search=account&take=25` | Search shared role definitions, NOT company-owned roles |
| GET | `/roles/{roleId}/members?pageNumber=1&pageSize=25&branchId=...` | Users with an exact-scope role assignment, including retained assignees |

Member paging parameters: `pageNumber >= 1`, `pageSize` from 1 to 100,
optional `userId`, `roleId`, `branchId`. Invalid/overflowing pagination returns 400.
Stable order is UserId. The list is not a username-sorted or full-text directory search.
Use the candidate picker to select a user, then filter members by `userId`; do not
pretend a bounded directory result is an exhaustive full-text member search.

- A branch filter requires that branch belong to the route company. Without a role
  filter it selects explicit members with AllBranches or an explicit access row for
  that branch. With a role filter it selects the exact assignment scope, even when
  branch access has since changed.
- With `roleId`, null `branchId` means exact **company-level assignment**, not all
  branch assignments. A supplied branch means exact **branch-level assignment**.
- Role filters include inactive/expired assignments; the response includes their flags
  and expiry. Do not present an assignment as effective authorization merely because
  it is present.
- Member detail includes *all* assignments for that member in the company, not just
  the role used to filter the page.
- Global-access-only users are not inserted into every company's member list.
  A known user's detail can have `hasExplicitMembership: false` and `hasGlobalAccess: true`.
- A retained role assignment without explicit membership does not create a default
  member row. The role-members endpoint intentionally includes retained assignees
  for cleanup/review. The member-page API can request the same view using
  `includeUsersWithoutMembership=true` together with `roleId`; the flag is invalid
  without a role filter. Such items have `hasExplicitMembership: false`.
- Missing metadata may be null in list items; no made-up names or implicit user records.
- Selected branch options include code/name/activity. AllBranches is represented by
  the mode, not by expanding every branch into the selected-branches array.

Page response:

```json
{
  "totalCount": 42,
  "pageNumber": 1,
  "pageSize": 25,
  "items": [
    {
      "companyId": "...",
      "userId": "...",
      "user": { "id": "...", "userName": "ahmed", "email": "ahmed@example.com", "isLockedOut": false },
      "hasExplicitMembership": true,
      "hasGlobalAccess": false,
      "branchAccessMode": 2,
      "branches": [],
      "roles": [
        {
          "assignment": {
            "id": "...", "userId": "...", "roleId": "...", "companyId": "...",
            "branchId": null, "isActive": true, "expiresAtUtc": null
          },
          "roleName": "Accountant"
        }
      ]
    }
  ]
}
```

Examples use the default enum values: SelectedBranches = 1, AllBranches = 2.
Follow the actual host's enum serialization configuration.

## Add member: additive onboarding

```json
{
  "userId": "...",
  "branchAccessMode": 1,
  "branchIds": ["..."],
  "roles": [
    { "roleId": "...", "branchId": "...", "expiresAtUtc": null }
  ]
}
```

- User must exist and not be locked; company and requested branches must be active.
- Requested selected branches are unioned with existing selected branches.
- Existing AllBranches is never downgraded by an additive request.
- AllBranches requests must not contain selected branch IDs.
- An explicit company role normally requires AllBranches access; branch roles need
  access to the exact branch. Existing global organization access is also honored.
- Existing matching active/unexpired role assignments are preserved, including expiry.
  Sequentially repeating an add does not duplicate those assignments or reset expiry.
- An existing inactive/expired assignment returns 409. Use its explicit update API
  instead of silently reactivating it.
- No Identity UserRole, global organization access, or permission grant is created.
- At most 100 requested roles and 1000 selected branch IDs. Duplicate role/scope
  pairs and empty identifiers are invalid.
- Existing selected branches that are now inactive can cause validation to reject
  the merged access. Resolve them with an explicit reviewed access change; the add
  operation will not silently remove them.
- Role mutations use `IOrganizationRoleAssignmentService`, preserving delegation,
  self-escalation, expiry, audit-policy and scope checks. The coordinator is not an
  authorization bypass.

Access is flushed inside the transaction before assignment validation queries it.
A later role failure rolls back the access and earlier role changes. On success,
refetch detail; do not issue the old access/role writes again from the browser.

### Transaction boundary

The coordinator requires a transactional UoW and calls `RequireAtomicTransaction()`.
It joins a transactional ambient unit or owns one through the existing mutation
wrapper. Actual commit is the outermost transaction's completion, not a nested
CompleteAsync. Revisions and role policy completion hooks run only after commit.

All enlisted relational contexts must share a supported physical connection and
transaction. Independent databases/transactions are rejected, not partially committed.
This includes host Identity/policy integrations that enlist databases during the
operation. Configure shared contexts/ExistingConnection as appropriate. No distributed
transaction or cross-service HTTP atomicity is claimed.

Sequential retries preserve existing grants. This is not an idempotency-key API:
concurrent requests can still race against database unique constraints. Refetch after
an uncertain result; do not hide concurrency/transaction failures as success.

## Explicit access replacement

1. Read detail and let the operator choose the intended access.
2. POST `/access/preview` with the existing `SetCompanyAccessRequest` shape:

```json
{ "branchAccessMode": 1, "branchIds": ["..."] }
```

3. Display `reducesExplicitAccess`, `hasGlobalAccess` and the conservative
   `potentiallyAffectedRoleAssignmentIds` against the known assignment detail.
4. PUT `/access` with:

```json
{
  "branchAccessMode": 1,
  "branchIds": ["..."],
  "expectedAccessVersion": "version returned by preview"
}
```

A changed access snapshot returns 409. Reload and preview again. The version is a
hash of access state, not a signed approval token, database rowversion, or complete
serializable concurrency guarantee. Roles may change between preview and save; the
preview is advisory, not an effective-permission calculation. Applications requiring
strict concurrent-write serialization must enforce it across *all* writers, including
legacy access APIs; this additive API introduces no persistent concurrency column.

Only access is replaced. Roles are retained; affected company assignments can still
contribute in accessible branch contexts. Do not label every preview item as a revoked
role. Global organization access can keep the user authorized despite reducing their
explicit membership.

## Removal and role management

DELETE `/members/{userId}` is idempotent for missing explicit memberships. It removes
explicit company access (and branch access via the existing FK cascade), not the user,
roles, permission grants or global access. Restoring access may make retained roles
usable again. Show this clearly before removal.

Continue using existing `/api/organization/role-assignments` for role-only create,
activation/expiry update and delete. Role removal must not call membership DELETE.
Shared role definition changes stay in Identity. Permission grants stay in Permissions;
use its target resolver/editor rather than building provider keys in the UI.

## Authorization

Endpoint gates and service authorization both apply. No new broad admin bypass or
automatic grants were added:

| Operation | Service checks |
|---|---|
| Member page/detail, role member page | `organization:access` AND `organization:roleAssignments` for the route company |
| Candidate picker | `organization:access:manage` |
| Branch picker | `organization:access` |
| Shared role picker | `organization:roleAssignments` |
| Add | `organization:access:manage`; role management for each requested assignment; normal assignment policies for newly created assignments |
| Access preview | `organization:access:manage` AND `organization:roleAssignments` |
| Replace/remove access | `organization:access:manage` |

Existing Access permissions are U-only management definitions. A permissions-only
scoped delegate does not automatically gain company membership directory or access
management authority. Existing Organization/Permissions bridge rules remain unchanged.
Do not make the UI imply that ManageGlobal permissions alone grants every Organization
management capability. Actor permissions must be provisioned explicitly.

Built-in membership access changes reuse existing change handlers and revision
invalidation. Role changes reuse existing post-commit role audit policies. No separate
persistent membership audit store has been introduced; applications needing additional
access-change audit detail must provide that integration rather than infer it from
role audit entries.

## Application layout

`Ramsha.Organization.Application` now groups implementation files by responsibility:

```text
Access/          OrganizationAccessService
Authorization/   OrganizationManagementAuthorizer
Common/          OrganizationApplicationServiceBase
Membership/      Membership query/coordinator, access preview, role queries
Organization/    OrganizationService facade and Companies/Branches/Groups partials
RoleAssignments/ OrganizationRoleAssignmentService
OrganizationApplicationModule.cs
```

Public namespaces and class names are unchanged. Splitting the legacy facade does
not remove its old methods or force existing callers to inject new services.

## Verification

`CompanyMembershipTests` adds SQLite integration tests for replacement contexts,
database paging and bulk enrichment, additive/repeated onboarding, rollback after
policy failure, preview/stale snapshots, preserved roles/global access, authorization,
foreign branches, bounded pickers, and ambient-commit notifications. Existing controller
policy/cache tests include the new controllers.

Run with .NET 10:

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --filter 'FullyQualifiedName~OrganizationTests|FullyQualifiedName~BuiltInModulePermissionTests|FullyQualifiedName~AtomicUnitOfWorkTests'
```

The implementation environment did not have a .NET SDK. C# syntax checks and JSON
validation are not compilation or test execution; run build/tests before deployment.
