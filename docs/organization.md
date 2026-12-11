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

The reusable contracts in `Ramsha.Common.Domain` are available without the module:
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
**Ramsha.Common.Domain**. EF filter providers/interceptors and public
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

Reference `Ramsha.Organization.Identity`, enable Identity normally, and explicitly
add `r.AddOrganizationIdentity()` (or depend on `OrganizationIdentityModule`).
This adapter currently supports **Guid Identity IDs**, including replacement user
and role classes. Non-Guid apps can use the base module with their own directory.

It adds a separate `OrganizationRoleAssignment` relation. Existing Identity
`UserRole` rows/tables are unchanged. When enabled, it **adds an independent scoped
R resolver without replacing the global role resolver**:

- Global roles apply in every company/branch, just like global direct U grants.
- No valid organization scope = no scoped-role contribution; global roles still apply.
- Global permission grants do not create company/branch membership or bypass organization access checks.
- Company scope uses company-wide assignments only; branch scope includes company
  assignments plus that exact branch's assignments.
- User lockout, live membership, active flag, expiry and role existence are checked.
- Permission-store `R` keys remain **RoleName**, never RoleId. Roles are resolved by
  ID on every evaluation, so role renames use the new name and deleted roles stop
  granting. Existing permission-store rename/delete maintenance remains unchanged;
  no silent RoleId conversion or migration occurs.
- `RolePermissionValueResolver` uses the global `IRolePermissionKeyProvider` (authenticated
  claims by default). `ScopedRolePermissionValueResolver` uses the separate
  `IScopedRolePermissionKeyProvider`, implemented by `OrganizationRolePermissionKeyProvider`.
- Both resolvers read the same stored `R + exact RoleName` grants. `Providers = ["R"]`
  enables either membership source; `["U"]` enables neither. No new grant provider,
  scoped grant key or database migration is introduced.
- Direct U grants are unchanged. Within a valid scope, effective permissions are the
  union of U, global R, scoped R, UC and UCB, subject to definition provider restrictions.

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

Add `OrganizationIdentityModule` only if the app uses scoped Identity roles.
ERP-specific Department entities, mappings, services, permissions and onboarding
handlers remain in those two ERP projects. Reuse framework memberships, scope,
interceptors and APIs; do not duplicate Company/Branch or consumer-side scope
adapters in Identity.


### Module responsibility boundaries

- Identity owns users, global roles/UserRole and Identity policy execution. It does not reference Organization or Permissions.
- Organization owns memberships, scoped assignment entities **and the assignment use case** (`OrganizationRoleAssignmentService`, now implemented in Organization.Application). The service uses framework `IUserFinder<Guid>` / `IRoleFinder<Guid>`, not Identity managers; its namespace now matches that application layer.
- `IOrganizationRoleAssignmentReader` / `OrganizationRoleAssignmentReader` is the single Organization-owned query for active, unexpired role links and company-wide/exact-branch scope matching. It does not confer access: callers still validate active users and membership before querying.
- Organization.Identity enables Identity-backed framework finders, enables the assignment service/controller and adds scoped runtime R evaluation without replacing global roles. Loading Organization alone still does not activate scoped Identity roles or their API.
- Permissions owns grants and management/audit behavior. Permissions.Identity enables Identity-backed framework finders and owns permission role lifecycle maintenance without Organization. Permissions.Organization adds UC/UCB resolvers and scoped delegation policy. The resolvers live in the Permissions.Organization namespace and assembly, not the base Permissions.Application assembly.
- Organization's management adapter consumes `IScopedRoleAssignmentAuthorizer`, not the concrete workspace authorizer. Neither base module depends on the optional adapter.
- The base Permissions module no longer registers workspace evaluation caches merely to satisfy type discovery. Framework finder defaults are neutral and fail closed; only workspace activation registers its caches; discovered optional resolvers remain inert without activation. No discovery exclusions or special attributes are used.

Public routes, DTOs, grant keys and database mappings are unchanged. There are no migrations, UserRole conversions or new projects in this refactoring.


Organization directly consumes framework `IUserFinder<Guid>` / `IRoleFinder<Guid>`;
Identity supplies their query implementations without a module-local directory adapter. Its role-link deletion handler is an Identity lifecycle subscriber,
not a dependency of Permissions' role manager. See [framework user/role finders](identity-directory.md).
