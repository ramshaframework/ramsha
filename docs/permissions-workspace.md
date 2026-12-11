# Permissions workspace extraction

The reusable services formerly registered by ERP `AppPermissionsModule` now live
in **Ramsha.Permissions**. No ERP implementation project is referenced by Ramsha.
Core permission runtime behavior remains unchanged. The persistence contract now includes both grants and audit logs (upgrade steps below).
PermissionsApplicationModule includes the workspace services and security policy; scoped
Organization integration remains opt-in. Grants and audit storage share one Permissions context:

```csharp
// General permission workspace, with an application-supplied framework finders:
r.AddPermissions();

// Identity-backed finders + global role membership (no Organization dependency):
r.AddIdentity().AddPermissions();

// Full Organization + Guid Identity adapter, UC/UCB, scoped roles and delegation:
r.AddIdentity().AddOrganizationIdentity().AddPermissions().AddOrganizationPermissions();
```

`AddOrganizationPermissions` is in the optional `Ramsha.Permissions.Organization`
package/namespace. It depends only on PermissionsContractsModule and
OrganizationContractsModule plus neutral framework contracts/services. It activates neither
Application module, either root, built-in APIs, EF contexts, middleware nor Identity. With built-in Identity explicitly add `AddIdentity()` and
`AddOrganizationIdentity()` as above; the latter installs scoped-link deletion cleanup.
Custom user systems provide framework finders instead and omit these Identity calls.
Hosts must explicitly select persistence and optional APIs. For the full built-in stack,
use `AddOrganization().AddPermissions().AddOrganizationPermissions()` plus finders;
OrganizationIdentity already enables the Organization root in the Identity example above.
Do not re-register the old ERP implementations.
In modular ERP use `DependsOn<OrganizationPermissionsModule>()` from
`AppPermissionsModule` and keep `AppOrganizationModule` / `AppIdentityModule` as
separate app-owned modules and contexts. With built-in Identity explicitly depend on
IdentityModule and OrganizationIdentityModule from the appropriate app-owned modules;
OrganizationPermissionsModule no longer supplies them transitively. Explicitly compose
PermissionsModule and OrganizationModule (or the desired API/Persistence modules) in the
owning application modules; integration alone does not register built-in repositories. All replacement user/role classes are
resolved from the existing prepared Identity replacement options. Guid IDs are
required by the Organization adapter; custom/non-Identity systems can implement
`IUserFinder<Guid>` and `IRoleFinder<Guid>` from Ramsha.Common.Domain with the general workspace.

## Ownership

| Former ERP service | Framework owner |
| --- | --- |
| workspace DTOs, audit/revision/cache ports | Permissions.Contracts |
| `PermissionProviderNames`, `ScopedPermissionKey` | Permissions.Shared |
| `PermissionAuditLog`, audit repository and committed-grant hook | Permissions.Domain |
| audit mappings/context and ordered filtered database paging | Permissions.Persistence |
| `PermissionRevisionStore`, request grant preloader/store, evaluation cache | Permissions.Application |
| `EffectivePermissionsService`, target resolver, audit service | Permissions.Application |
| audited canonical-service decorator, explicit admin-grant seeder | Permissions.Application |
| target-aware management authorizer (formerly `ErpPermissionManagementAuthorizer`) | Permissions.Application |
| UC/UCB and RC/RCB resolvers (enabled by Organization composition only) | Permissions.Organization |
| effective/target/audit workspace endpoints | Permissions.Api |
| Shared user/role finder contracts / Identity-backed query implementations | Common.Domain / Identity.Domain |
| Global membership guard using framework IUserFinder.HasRoleAsync directly | Permissions.Application |
| Scoped assignment delegation/audit bridge | Permissions.Organization |
| Scoped link cleanup on role deletion | Organization.Identity |
| user/role company and branch access tables, role access management and deletion cleanup | Organization / Organization.Identity |

There is no `ExplicitRegistration` attribute or new discovery exclusion mechanism.
Workspace service implementations are ordinary module-local DI registrations.

## ERP keeps its own AppPermissionsDbContext

Keep only **Permissions** + **Permissions.Contracts** in ERP. The first contains
`AppPermissionsDbContext`; it does not need copies of the framework services.

```csharp
[ConnectionString("Permissions")]
public sealed class AppPermissionsDbContext(DbContextOptions<AppPermissionsDbContext> options)
    : DbContextBase<AppPermissionsDbContext>(options), IPermissionsDbContext
{
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<PermissionAuditLog> PermissionAuditLogs => Set<PermissionAuditLog>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ConfigurePermissions();
        base.OnModelCreating(builder);
    }
}
```

Register from `AppPermissionsModule.BuildServices` using the same ERP helper used
for `AppIdentityDbContext` and `AppOrganizationDbContext`:

```csharp
context.Services.ConfigureCommonPersistenceModule<AppPermissionsDbContext>(
    AppPermissionsDbContextProperties.DefaultSchema,
    dbContextBuilder: options => options.ReplaceDbContext<IPermissionsDbContext>());
```

**Replace one contract only**: both grant and audit repositories use `IPermissionsDbContext`.
The framework has one `PermissionsDbContext`, containing both sets; Workspace does not register
or replace persistence. Keep AppPermissionsDbContext independent from AppIdentityDbContext and
AppOrganizationDbContext. No general AppDbContext merging is necessary.

`ConfigurePermissions()` now maps both `Permissions` and `PermissionAuditLogs` using their
existing table/column/index names. Apps upgrading from the old grants-only model must review
and provision the added audit table via their own migrations. Apps already using the previous
Workspace model keep the same schema; removing the second context does not require moving data.
No migration is generated or applied by this patch. Audit services/writes are included with PermissionsApplicationModule even
though the unified EF model includes the audit entity.

## Contracts and keys

- `U` = user ID; `R` = **exact RoleName**, not RoleId.
- `UC` = `user:{lowercase-D-guid}|company:{lowercase-D-guid}`.
- `UCB` additionally appends `|branch:{lowercase-D-guid}`.
- The server target resolver builds composite keys. Reject malformed, reordered,
  noncanonical, empty or extra segments; never build composite keys in the UI.
- The editor operates on the exact selected target, independently of active
  session headers. Existing `/editor`, `/entry` and batch contracts are retained.
- Management capability names are framework-owned: `permissions`,
  `permissions:manage`, `permissions:manageGlobal`, `permissions:manageRoleAssignments`.
  Configure `PermissionManagementOptions.PermissionName` to use an application-owned root.
- The workspace owns those four definitions and their explicit child hierarchy;
  **remove their duplicate definitions from ERP**. ERP may keep its other
  Identity/business definitions, including its Users/Roles UI definitions.
- Global management requires a **direct U grant**, independently of provider
  restrictions supplied by a consumer definition. Scoped or role grants cannot
  become global delegation authority. Business providers remain U/R/UC/UCB.

## Authorization and invalidation

The workspace authorizer is resource-aware and protects canonical management
services as well as workspace functions. It validates actor and target liveness,
branch ownership, exact role names, scope membership and delegation ceilings.
Shared R grants and U grant writes require global authority. Scoped managers
cannot grant unheld permissions, delegate reserved global capabilities, or grant
new permissions/activate roles for themselves. Revoking stale grants remains
possible without pretending their target still has a valid membership.
`PermissionManagementOptions.GlobalOnlyPermissions` can extend the reserved set.
The old bootstrap **claim bypass was deliberately not copied**.

Branchless effective snapshots require AllBranches access, not merely company
membership. Global R, company RC and branch RCB evaluate independent memberships and
independent grant keys; scoped memberships never consume R grants or fall back to the
other scope's grants. RoleCompanyAssignment and RoleBranchAssignment preserve per-user role
assignment. See [Scoped role access](scoped-role-access.md) for resolver details, scoped
target management and the application-owned storage/grant upgrade.
Role creation, rename and deletion no longer maintain permission grants automatically.
No Permissions-specific RoleManager is installed. R/RC/RCB rows retain their original
exact-name keys until an explicitly authorized application operation changes them.
Review/revoke/regrant deliberately; a reused role name can consume surviving grants.
Organization's separate role-deletion hook still cleans both role-access tables and
rolls back with the owning transaction. It does not mutate permission grants.

Grant mutation success notifications originate from the **permission manager's
post-commit hook**, including trusted direct-manager calls and seeding. Nested
child `CompleteAsync` is not treated as a commit. Rejected canonical requests
are audited as failures, never as successes. Audit storage uses an independent
UoW; audit write failures are logged without misrepresenting an already committed
primary write. Audit reads put the authorized company/branch predicate **before**
ordering/paging. There is no arbitrary global truncation before authorization.

Grant preloading is request-scoped, sequential by provider, chunked, and caches
empty targets only after successful database queries. Permission checks still
run through `IPermissionChecker(principal, name)`. Evaluation caches are also
request-scoped, never shared positive membership caches. `IPermissionRevisionReader`
is a UI freshness token, **not** server authorization or token revocation.

## API (all require authentication)

Existing canonical management routes stay unchanged. The workspace adds:

| Method | Route | Input |
| --- | --- | --- |
| GET / POST | `/api/permissions/effective` | own scope and optional permission names |
| GET | `/api/permissions/targets/options` | `search` query |
| GET | `/api/permissions/targets/companies/{companyId}/branches` | route company |
| POST | `/api/permissions/targets/resolve` | `ResolvePermissionTargetRequest` JSON |
| GET | `/api/permissions/audit-logs` | `PermissionAuditLogFilter` query |

Responses are no-store. Effective snapshots can take `X-Company-Id` and
`X-Branch-Id` headers or explicit body/query targets; all requested scope IDs
are validated. No client-supplied user ID selects another user's snapshot.
Target options/resolution and audit reads require management read authority.

## Trusted initial grants, never startup restoration

`IDefaultAdminPermissionSeeder.SeedAsync(existingUserId, exactRoleName)` is an
explicit **trusted installation** API. It grants missing eligible U/R definitions
in bounded manager transactions, is idempotent, and creates neither users nor
roles. Nothing invokes it automatically. Do not retain ERP startup hooks that
restore all administrator grants on every boot. No signing keys/passwords or
bootstrap claims are introduced.

## ERP cleanup

Remove the old `PermissionRevisionStore`, request store/preloader, evaluation
cache, UC/UCB resolvers, scoped role-key/resolver implementation, audit model/mappings,
workspace controller/services, retired automatic role-grant maintenance, audited decorator and
seeder implementations/registrations from ERP once its schema/data mapping has
been reviewed. Import the framework contracts instead of retaining duplicate
interfaces. Remove legacy ERP copies; the framework R/RC/RCB resolvers intentionally coexist. Do not run duplicate audited decorators.
Replace references to `ErpPermissionManagementAuthorizer` with the new
the appropriate `IPermissionManagementAuthorizer`, `IPermissionWorkspaceAccess`, or
`IScopedRoleAssignmentAuthorizer` contract instead of coupling UI/query services to the
concrete `WorkspacePermissionManagementAuthorizer`.
Keep only app-specific permissions, presentation and genuine ERP rules in the
app projects. The old narrow `IAppPermissionsDbContext` is unnecessary when it
only duplicated the framework grant/audit sets.

### Application-owned management names

The default root is `permissions`; there is no Identity or ERP naming dependency.
Applications can configure the root before building the service provider:

```csharp
builder.Services.Configure<PermissionManagementOptions>(options =>
{
    options.PermissionName = "security:permissions";
    options.GlobalOnlyPermissions.Clear();
    options.GlobalOnlyPermissions.UnionWith(new[] { "security:users", "security:roles", "translations:manage" });
});
```

Definitions and both workspace/Organization authorization use the configured root and its
explicit `:manage`, `:manageGlobal`, `:manageRoleAssignments` children. The configured
`:manageGlobal` capability is always global-only, even when the collection is cleared.
The collection is application-owned; add any other application's privileged capabilities
(e.g. Organization administration) here rather than coupling the framework to their names.
Changing the root does not rename persisted grants or silently migrate role keys.


## Contract cleanup / ERP upgrade checklist

This cleanup intentionally removes compatibility shims. No database mappings or routes changed,
so this patch itself requires **no EF migration**. ERP changes are explicit:

1. Replace `PermissionWorkspacePermissions.Permissions.*` with `PermissionManagementPermissions.*`.
   The default root is now `permissions`, not `identity:permissions`. To retain deployed grant
   names, configure `PermissionManagementOptions.PermissionName = "identity:permissions"`.
   Otherwise migrate/regrant those names explicitly in your own deployment; no automatic rename occurs.
2. Move `PermissionName` / `GlobalOnlyPermissions` configuration from `PermissionWorkspaceOptions`
   to `PermissionManagementOptions`. Activation (`Enabled`) alone stays in workspace options;
   the unused `OrganizationScopes` flag was removed. List all ERP global-only capabilities
   (for example `identity:users`, `identity:roles`, `organization:access:manageGlobal`,
   `translations:manage`) explicitly. The configured management `:manageGlobal` is always reserved.
3. Replace `IPermissionAuditService` with `IPermissionAuditWriter` for trusted mutation-side
   recording or `IPermissionAuditQueryService` for authorized management reads. Their implementations
   have separate dependencies; the writer does not depend on a management authorizer.
4. User/role reads use framework `IUserFinder<Guid>` / `IRoleFinder<Guid>`. Global shared-role
   self-escalation checks call `IUserFinder<Guid>.HasRoleAsync` directly; custom user systems must
   implement live global membership there. `IScopedRoleAssignmentReader` now contains only scoped
   company/branch reads. The contract lives in the `Ramsha.Common.Domain` project and namespace;
   Organization implements it directly, otherwise Common.Domain supplies empty reads.
   There is no permission-specific role-assignment contract or forwarding adapter.
   No active-user finder means management is denied; there is no unknown-membership adapter bypass.
5. `IEffectivePermissionsService.GetForCurrentUserAsync(request, cancellationToken)` reads its
   caller from `IPrincipalAccessor`. No principal/header arguments; trusted jobs can use the existing
   principal scope API. HTTP scope precedence is handled exclusively by the controller:
   explicit company clears an inherited header branch unless a branch was explicitly supplied.
6. `DefaultPermissionIdentityDirectory` is an Application fallback, not a Contracts type.
   Contract feature folders replace the catch-all Workspace folder; existing root Contracts namespace
   remains consistent with the rest of the module. Implementations are never placed in Contracts.
7. Scoped assignment service namespace is now `Ramsha.Organization.Application`; UC/UCB resolvers
   use `Ramsha.Permissions.Organization`, matching their owning assemblies. Update ERP imports.

The seeder is a trusted explicit operation, not an Identity startup hook. No duplicate models,
new projects, discovery exclusions, legacy endpoints or forwarding wrappers were introduced.


### Single-context persistence upgrade

- Remove `PermissionWorkspaceDbContext` / `IPermissionWorkspaceDbContext` usage; those types were deleted.
- Implement `IPermissionsDbContext` with `Permissions` and `PermissionAuditLogs` sets.
- Replace only `IPermissionsDbContext` and call only `ConfigurePermissions()`.
- Remove `ConfigurePermissionWorkspace()` and the second context replacement/registration.
- Both repositories resolve through the same contract and participate in the owning UoW.
  Audit writer still deliberately persists post-commit audit entries in its independent UoW;
  one context type does not mean one DbContext instance across independent transactions.


### Identity-only integration and shared user/role reads

See [Framework user/role finders](identity-directory.md) for `IUserFinder<TId>` / `IRoleFinder<TId>`,
direct `AddIdentity().AddPermissions()` composition (no Organization), and
transactional Organization-owned role-link cleanup. Do not duplicate user/role queries in each application module.


### Workspace access replacement boundaries

`IPermissionWorkspaceAccess` (Permissions.Contracts) supplies actor liveness, UI capability
reads and exact-scope read/update capability checks. The default is the existing workspace
authorizer, but consumers can replace this contract before or after Permissions application registration.
Effective snapshots, target catalogs and audit reads consume the contract, not that concrete
class. `ActorPermissionCapabilities` now lives in Permissions.Contracts as well.

`IPermissionManagementAuthorizer` remains the independent target/operation guard. Target
resolution uses this guard for ReadAssignments in addition to the capability contract;
replacing UI capability reads must not silently bypass application target authorization.
`IScopedRoleAssignmentAuthorizer` is write-only: it exposes `AuthorizeWriteAsync` for
role-assignment delegation checks. Actor/capability/scope reads use
`IPermissionWorkspaceAccess`; the former duplicate actor/capability DTOs and read methods
on the assignment authorizer are removed without compatibility aliases. The default write
guard still authenticates the caller independently, verifies actor-ID consistency, checks
scope authority and prevents self-assignment or exceeding the scoped delegation ceiling.
Applications changing the full security policy must configure all relevant contracts
consistently; replacing one contract does not implicitly replace the others.


### Single application module and contracts-only integration

Permissions has one application module: `PermissionsApplicationModule`. It registers the
existing application service, management policy, evaluation cache, audited services,
effective snapshots, target catalog, revision store and seeder together. There is no
separate workspace module, registration extension or builder activation. The only root
entry point is `AddPermissions()`; an application-only host uses
`r.AddModule<PermissionsApplicationModule>()` and supplies repositories/UoW itself.

`AddOrganizationPermissions()` depends only on Permissions.Contracts,
Organization.Contracts and neutral Common.Domain/framework services. It registers the
integration policies and resolvers, but does not activate either Application module or
install concrete implementations. Hosts explicitly compose PermissionsApplicationModule
and OrganizationApplicationModule (or their full roots), or implement the consumed
contracts themselves. Missing evaluation contracts produce no scoped grants; attempting
management without the required authorization implementations fails rather than bypassing
security.

The resolver read contract `IScopedPermissionEvaluation` is in Permissions.Contracts;
`ScopedPermissionEvaluationCache` implements it in Permissions.Application. The integration
never resolves that concrete class. Actor/scope management reads and assignment write
checks use the existing separate contracts. Non-role Organization operations retain their
authenticated exact-permission policy without constructing an Application implementation.
Registration order preserves integration authorizers because default Organization services
use TryAdd and neither Application module depends on the optional integration.
