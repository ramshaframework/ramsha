# Optional Organization module

`Ramsha.Organization` owns companies, company groups, branches, live organization
memberships, and shared organization scoping. It is **opt-in**. Referencing its
package does not enable EF isolation or change Identity's global `UserRole` schema.
There are no automatic migrations, accounts, passwords, grants, or startup seeders.

## Enable

```csharp
services.AddRamsha(r => r.AddOrganization());
```

Or depend on `OrganizationModule` from an application module. Configure an EF
provider as usual, and the `Organization` connection string (or the normal default
connection fallback). Apply **your own** migration. The module registers
`IOrganizationDbContext` / `OrganizationDbContext`, all organization repositories,
API controllers, permissions and Arabic/English localization.

### ERP-owned replacement context (same pattern as AppIdentityDbContext)

Keep `AppOrganizationDbContext` inside ERP's **Organization** project, separate
from `AppIdentityDbContext` and any general application context. It implements
`IOrganizationDbContext` and derives from `RamshaEFDbContext<AppOrganizationDbContext>`
(or the application's existing compatible `DbContextBase<AppOrganizationDbContext>`).
Declare all seven built-in DbSets from `IOrganizationDbContext`, plus `Departments`.
Apply `ConfigureOrganization()` and the ERP Department mapping **before** the base
`OnModelCreating` call. Keep existing table/schema names when migrating old data.

Register in **AppOrganizationModule.BuildServices**, after the dependency on
`OrganizationModule` (or `OrganizationIdentityModule`) has registered its services:

```csharp
context.Services.AddRamshaDbContext<AppOrganizationDbContext>(options =>
{
    options.AddDefaultRepositories(includeAllEntities: true);
    options.ReplaceDbContext<IOrganizationDbContext>();
});
```

If ERP already uses `ConfigureCommonPersistenceModule<TContext>` for
`AppIdentityDbContext`, use the same helper for `AppOrganizationDbContext`, passing
`ReplaceDbContext<IOrganizationDbContext>()` in its `dbContextBuilder` callback.
Do not register the context twice. Built-in repositories use the replaceable
`IOrganizationDbContext` contract, so module services and ERP Department services
operate on the replacement context. Replacement is by **interface**, not class
inheritance from `OrganizationDbContext`.

No Organization DbSets/mappings/replacement registration are needed in the general
`AppDbContext`. Keep ERP at two module projects, **Organization** and
**Organization.Contracts**; the context lives in the first, not a third project.

### Alternative: existing shared application context

For applications that deliberately choose a shared context (not ERP's preferred
separate-context arrangement):

To include the model in an existing application DbContext, implement
`IOrganizationDbContext`, call `builder.ConfigureOrganization()` in
`OnModelCreating`, and use Ramsha's existing `ReplaceDbContext<IOrganizationDbContext>()`
registration. Keep `ConfigureOrganization()` **before** the base model-filter call
when introducing new model types there. Custom table/schema mapping goes after
`ConfigureOrganization()`. No schema name is imposed.

The neutral organization scope interfaces and DTOs live in `Ramsha.Core`, retaining the
`Ramsha.Common.Domain` namespace, and are available without enabling CommonDomainModule.
Runtime defaults and the ambient scope implementation remain in Common.Domain.
The reusable contracts include:
`ICurrentOrganization`, `ICompanyOwned`, `IBranchOwned`,
`IOrganizationScopeAccessValidator`, `IPermissionRevisionInvalidator`,
`IGlobalOrganizationAccessSeeder`, and `IUserFinder<Guid>`. Default validation
and user lookup deny access; default invalidation and seeding do nothing. Replace
these services with application implementations when needed. Non-Identity apps
must provide `IUserFinder<Guid>` before granting memberships.

## Scoped business data

```csharp
public class Department : Entity<Guid>, ICompanyOwned, IBranchOwned
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = "";
}

[Authorize]
[OrganizationContext(OrganizationContextRequirement.Branch)]
public class DepartmentsController : RamshaApiController { /* ERP endpoints */ }
```

Both the attribute and `OrganizationContextRequirement { None, Company, Branch }`
are in **Ramsha.Core**. Ownership interfaces and the ambient scope are in
**Ramsha.Core** (namespace `Ramsha.Common.Domain`). EF filter providers/interceptors and public
`RamshaEFDbContext.CurrentOrganization` are in **Ramsha.EntityFrameworkCore**.
A branch-owned entity must also be company-owned.

Without opt-in, existing queries/writes retain their behavior. With
`OrganizationModule` (or explicit `services.AddOrganizationDataIsolation()`):

- No company selection: company/branch-owned queries return no rows.
- Selected company: company-owned rows match that company.
- Selected branch: branch-owned rows match that branch **and** company.
- Null branch: branch-owned rows across the selected company are visible.
- Inserts stamp missing ownership, reject mismatches, and require a branch for
  branch-owned entities. Updates/deletes reject cross-scope ownership and branch
  reassignment. Original ownership concurrency predicates protect detached writes.
- Both sync and async `SaveChanges` are checked. EF's model/query caches remain
  enabled; expressions read the current context at execution time.

Raw SQL, `ExecuteUpdate`/`ExecuteDelete`, bulk libraries, and explicit filter
suppression bypass tracked SaveChanges checks. They are trusted infrastructure
APIs, **not** authorization boundaries. Do not expose arbitrary IDs, raw queries,
or filter-disabling switches to clients. An attached row must carry its original
ownership; a missing/forged original is rejected or causes a concurrency failure.

### HTTP selection and Scalar

Use the normal bearer/cookie authentication plus these **request headers**:

```http
X-Company-Id: 11111111-1111-1111-1111-111111111111
X-Branch-Id: 22222222-2222-2222-2222-222222222222
```

They are headers, not query/body fields. The organization pipeline contributor
runs after routing/authentication and before authorization. It validates live
company/branch state, company ownership of the branch, and the caller's membership.
Malformed/duplicate/empty IDs return 400, unauthenticated requests 401, denied scope
403. `[AllowAnonymous]`, unmarked endpoints, and explicit `None` ignore headers
and execute without an organization selection.

**Company-only scope requires AllBranches or global access.** SelectedBranches
membership alone must not allow someone to drop the branch header and read every
branch. To work with a specific accessible branch on a Company endpoint, send
both headers. Scope membership is not a business-permission grant: keep
`[Authorize(PermissionName)]` on business endpoints too.

`ICurrentOrganization.Change(companyId, branchId)` is a trusted server API, not
permission validation. Jobs must explicitly validate the target user/scope before
changing it, run repository operations in a unit of work, and dispose the scope.
Nested scopes restore their parent; parallel async flows do not share mutable scope.

## Management API

All management endpoints require authentication **and service-level permission
checks**, including direct invocations of application services. They are global
management endpoints (`None`); organization headers cannot turn a role or membership
into delegation authority. Defaults require exact `U` grants (key = UserId).
Replace `IOrganizationManagementAuthorizer` explicitly for delegated policies.
It receives the permission and target company/branch, so a delegated implementation
must validate the target as well as the caller; never grant delegation from a read
permission alone.

| Path | Operations / target |
| --- | --- |
| `/api/organization/companies` | GET list, POST `CreateCompanyInput` JSON |
| `/api/organization/companies/{id}` | GET detail |
| `/api/organization/companies/{companyId}/branches` | POST branch JSON |
| `/api/organization/companies/{companyId}/branches/{branchId}` | DELETE |
| `/api/organization/companies/{companyId}/main-branch?branchId=...` | PUT |
| `/api/organization/companies/{companyId}/group?groupId=...` | PUT |
| `/api/organization/companyGroups` | GET / POST; `/{id}` DELETE |
| `/api/organization/organizationAccess/global?targetUserId=...` | PUT / DELETE |
| `/api/organization/organizationAccess/companies/{companyId}?targetUserId=...` | PUT access JSON / DELETE membership |
| `/api/organization/myOrganizationAccess/companies` | GET caller's companies |
| `/api/organization/myOrganizationAccess/companies/{companyId}/branches` | GET caller's branches |

Example membership body:

```json
{ "branchAccessMode": 1, "branchIds": ["22222222-2222-2222-2222-222222222222"] }
```

`SelectedBranches = 1`, `AllBranches = 2` (send an empty branch list for 2).
Company/branch and access-management permissions are separate exact colon names
under `OrganizationPermissions`; children are defined explicitly. Global access
management has its own `organization:access:manageGlobal` permission. A **global
organization access grant bypasses membership only**, not business permissions,
active-state checks, or management authorization.

Mutations use transactional repository/UoW access. Revision notifications are
registered with `OnCompleted`, so they run after the real commit, not a nested
child's `CompleteAsync`. Implement `IPermissionRevisionInvalidator` to invalidate
application configuration/permission revisions. Membership decisions themselves
have no shared positive cache. `CompanyCreatedIntegrationEvent` and
`BranchCreatedIntegrationEvent` flow through the existing UoW local-event mechanism;
ERP onboarding handlers, departments and defaults belong to the consuming app.
Reads/direct calls to validators and permission checks use the caller's ordinary
Ramsha unit of work; HTTP's standard UoW middleware supplies it.

Trusted installation tooling can explicitly call
`IGlobalOrganizationAccessSeeder.EnsureGlobalAccessAsync(existingUserId)`.
It checks that the user exists and is idempotent. Nothing calls it automatically;
provision initial management permission grants using your normal trusted permission
bootstrap process. No default admin is introduced.

## Optional Identity scoped roles

Role-assignment management is part of Organization.Application and Organization.Api.
`r.AddOrganization()` enables the assignment service and endpoints alongside the other
Organization services; there is no separate role-management module, builder call or
activation flag. It uses framework user/role finders without requiring built-in Identity.
Authorization and target/user/scope validation still run on every management operation.

With built-in Identity, reference `Ramsha.Organization.Identity`, enable Identity normally,
and explicitly add `r.AddOrganizationIdentity()` (OrganizationIdentityModule) to register
the Identity-specific scoped-link deletion hook. This hook does not own assignment service/API registration.
This adapter currently supports **Guid Identity IDs**, including replacement user
and role classes. Non-Guid apps can use the base module with their own directory.

Scoped user-role memberships use two tables: `RoleCompanyAssignment` (UserId + RoleId +
CompanyId) and `RoleBranchAssignment` (UserId + RoleId + CompanyId + BranchId), each with
activation and expiry. Ordinary Identity UserRole is independent and unchanged.
Permissions.Organization evaluates R (global), RC (company and its branches), and
RCB (exact branch) independently; scoped memberships never consume R grants or imply
ordinary UserRole. User organization access remains an independent prerequisite.

See [Scoped role access](scoped-role-access.md) for keys, resolver ownership, security,
management APIs and the required **application-owned storage upgrade** from the old
single assignment table. No migration or grant conversion is performed automatically.

`/api/organization/role-assignments` supports GET (query `userId`, `companyId`,
optional `branchId`), POST assignment JSON, PUT `/{id}` active/expiry JSON, DELETE
`/{id}`. Service checks precede disclosure/mutation. Create/activation requires
that the target user already has the selected scope; assignments do not grant
membership. Listings use the authorized exact target, with no global truncation
before authorization.

## ERP: only two app projects

Keep ERP's own **Organization** and **Organization.Contracts**, not copies of the
framework layers:

```csharp
public class AppOrganizationContractsModule : RamshaModule
{
    public override void Register(RegisterContext context)
        => context.DependsOn<OrganizationContractsModule>();
}
public class AppOrganizationModule : RamshaModule
{
    public override void Register(RegisterContext context)
        => context.DependsOn<AppOrganizationContractsModule>()
            .DependsOn<OrganizationModule>();
}
```

Organization already includes neutral scoped-role assignment management. Add
`OrganizationIdentityModule` explicitly when built-in Identity must clean those scoped
memberships on role deletion; Permissions.Organization no longer adds it implicitly.
ERP-specific Department entities, mappings, services, permissions and onboarding
handlers remain in those two ERP projects. Reuse framework memberships, scope,
interceptors and APIs; do not duplicate Company/Branch or consumer-side scope
adapters in Identity.


### Module responsibility boundaries

- Identity owns users, global roles/UserRole and Identity policy execution. It does not reference Organization or Permissions.
- Organization owns memberships, scoped assignment entities **and the assignment use case** (`OrganizationRoleAssignmentService`, now implemented in Organization.Application). The service uses framework `IUserFinder<Guid>` / `IRoleFinder<Guid>`, not Identity managers; its namespace now matches that application layer.
- Common.Domain owns `IScopedRoleAssignmentReader` alongside the user/role finders and its default reader; Organization implements it directly with `OrganizationRoleAssignmentReader` for separate active, unexpired company and exact-branch user-role links. It does not confer access: callers still validate active users and membership before querying.
- OrganizationModule includes assignment management; its Application module registers the service and its API owns the controller. There is no separate activation flag.
- Organization.Identity installs only the built-in Identity deletion hook. Enable Identity normally to supply its finders/stores.
- Permissions.Organization owns RC/RCB resolver integration and depends only on Permissions.Contracts, Organization.Contracts and neutral Common.Domain/framework services. It activates neither Application module, root, API, Persistence, Organization middleware nor Identity. Hosts compose the single PermissionsApplicationModule and OrganizationApplicationModule (or full roots), or provide contract implementations and infrastructure themselves.
- Permissions owns grants and management/audit behavior. Identity supplies framework finders; Permissions.Application queries IUserFinder directly for global membership without replacing the RoleManager or maintaining grants automatically. Permissions.Organization adds UC/UCB resolvers and scoped delegation policy. The resolvers live in the Permissions.Organization namespace and assembly, not the base Permissions.Application assembly.
- Organization's management adapter consumes `IPermissionManagementAccess` for the active actor, capabilities and exact-scope reads. The assignment policy consumes the same read contract plus the write-only `IScopedRoleAssignmentAuthorizer` for delegation checks. Neither depends on the concrete workspace authorizer, and neither base module depends on the optional integration.
- The single PermissionsApplicationModule owns evaluation caches and management services. Merely loading resolver assemblies does not enable scoped providers; contracts-only hosts without evaluation services receive no scoped grants. Default finders fail closed. No discovery exclusions or special attributes are used.

The unified assignment routes/DTOs remain useful over the two access tables. The Organization persistence contract and scoped permission semantics changed; see the storage upgrade guide. Ordinary UserRole and global R keys are unchanged.


Organization directly consumes framework `IUserFinder<Guid>` / `IRoleFinder<Guid>`;
Identity supplies their query implementations without a module-local directory adapter. Its role-link deletion handler is an Identity lifecycle subscriber,
not a dependency of Permissions' role manager. See [framework user/role finders](identity-directory.md).


### Dependency cleanup upgrade

Organization.Contracts no longer references or activates Common.Domain. It enables only
Authorization and Localization for its definitions/resources. Organization.Domain explicitly
enables CommonDomainModule for repositories, scope defaults and runtime services.
Neutral organization interfaces/DTOs moved to Core without namespace aliases; rebuild
consumers against the new assemblies. No schema changes or migrations are introduced.


### Shared scoped-role reader

Organization and Permissions share `IScopedRoleAssignmentReader` from the
`Ramsha.Common.Domain` project and namespace, not Core.
Common.Domain registers `DefaultScopedRoleAssignmentReader` with empty, cancellable reads.
Organization removes only that fallback and installs its scoped repository-backed reader;
explicit application readers remain authoritative. The former duplicate module-owned
reader contracts and the permission integration forwarding adapter are removed, not aliased.
There is no new project or database change. Global role membership still uses
`IUserFinder<Guid>.HasRoleAsync`; the scoped reader never grants company/branch access.

## Atomic role cleanup and same-scope permission freshness

With `OrganizationIdentityModule`, Identity role deletion and cleanup of both assignment
repositories require a transactional UoW with one **physical** relational transaction.
Separate Identity/Organization context types are supported; merging contexts is neither
required nor recommended. Configure the same database and actual `DbConnection`, respecting
Ramsha's `ExistingConnection` in provider options so the contexts share `DbTransaction`.
Identical connection-string text alone does not establish this. Independent databases,
connections, transactions, or unsupported transaction APIs are rejected by the opt-in
`IUnitOfWork.RequireAtomicTransaction()` guard, including later enlistments. This is not
distributed transaction support. Ordinary UoWs retain their existing behavior.

Organization mutations and the explicit global-access seeder notify the optional neutral
`IOrganizationChangeHandler` (Common.Domain) only after successful commit. With
`AddOrganizationPermissions()`, its scoped handler clears permission evaluation and batch
preload state in the **caller's DI scope**, before revision invalidation. Thus a check after
committed access revocation cannot reuse an earlier scope-access decision in that scope.
A joined child UoW defers notification until its parent commits; rollback/failed commit do
not notify. Organization itself has no Permissions dependency. Direct repository/SQL writes
bypass these service callbacks; custom writers must explicitly arrange equivalent postcommit
notification. This does not invalidate arbitrary application caches or other sessions.

## Organization settings integration

See [Organization-scoped settings](organization-settings.md) for the optional
`Ramsha.Organization.Settings` bridge, target discovery, ERP replacement and the
`Ramsha.Organization.Permissions` package/namespace rename.
