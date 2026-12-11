# Permissions workspace extraction

The reusable services formerly registered by ERP `AppPermissionsModule` now live
in **Ramsha.Permissions**. No ERP implementation project is referenced by Ramsha.
Core permission runtime behavior remains unchanged. The persistence contract now includes both grants and audit logs (upgrade steps below).
Workspace services and scoped management policy are opt-in; grants and audit storage share one Permissions context:

```csharp
// General permission workspace, with an application-supplied framework finders:
r.AddPermissionsWorkspace();

// Identity-backed finders + global roles + lifecycle (no Organization dependency):
r.AddIdentityPermissions();

// Full Organization + Guid Identity adapter, UC/UCB, scoped roles and delegation:
r.AddOrganizationPermissions();
```

`AddOrganizationPermissions` is in the optional `Ramsha.Permissions.Organization`
package/namespace. It composes `IdentityPermissionsModule` and
`OrganizationIdentityModule`; do not re-register the old ERP implementations.
In modular ERP use `DependsOn<OrganizationPermissionsModule>()` from
`AppPermissionsModule` and keep `AppOrganizationModule` / `AppIdentityModule` as
separate app-owned modules and contexts. All replacement user/role classes are
resolved from the existing prepared Identity replacement options. Guid IDs are
required by the Organization adapter; custom/non-Identity systems can implement
`IUserFinder<Guid>` and `IRoleFinder<Guid>` from Ramsha.Common.Domain with the general workspace.

## Ownership

| Former ERP service | Framework owner |
| --- | --- |
| workspace DTOs, audit/revision/cache/lifecycle ports | Permissions.Contracts |
| `PermissionProviderNames`, `ScopedPermissionKey` | Permissions.Shared |
| `PermissionAuditLog`, audit repository and committed-grant hook | Permissions.Domain |
| audit mappings/context and ordered filtered database paging | Permissions.Persistence |
| `PermissionRevisionStore`, request grant preloader/store, evaluation cache | Permissions.Application |
| `EffectivePermissionsService`, target resolver, audit service | Permissions.Application |
| audited canonical-service decorator, grant lifecycle maintenance, explicit admin-grant seeder | Permissions.Application |
| target-aware management authorizer (formerly `ErpPermissionManagementAuthorizer`) | Permissions.Application |
| UC/UCB resolvers (enabled by Organization composition only) | Permissions.Organization |
| effective/target/audit workspace endpoints | Permissions.Api |
| Shared user/role reader | Identity.Contracts / Identity.Domain |
| Identity projection adapter, global membership guard and permission role-manager integration | Permissions.Identity |
| Scoped assignment delegation/audit bridge | Permissions.Organization |
| Scoped link cleanup on role deletion | Organization.Identity |
| company/branch memberships, scoped assignment relation and R runtime role keys | Organization / Organization.Identity |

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
No migration is generated or applied by this patch. Audit services/writes remain opt-in even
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
membership. Global roles remain effective across every company/branch (like U),
while scoped roles contribute only within their active, accessible assignment scope.
`OrganizationIdentityModule` installs `ScopedRolePermissionValueResolver` alongside
`RolePermissionValueResolver`; it does not replace `IRolePermissionKeyProvider`.
The runtime R store key remains RoleName for both sources. A missing scoped role does
not remove a global role, and a global role does not grant organization membership.
Effective snapshots preload/deduplicate both role-name sets and report their union.
Provider catalogs list R once; definition restrictions apply to both R resolvers and
Deny retains precedence. Shared-role self-escalation checks inspect global UserRole
membership as well as scoped assignments, and scope-only authority cannot be promoted
into one's own shared role grants. Role lifecycle integration moves exact-name grants on rename, removes
them and scoped assignments on deletion, merges duplicate grant rows, rejects
orphan-grant role-name reuse on create, and notifies revisions/caches/audit only
on the real owning UoW's completion. Explicit custom RoleManager replacements
must preserve this integration or call `IRolePermissionGrantMaintenance` from
their own transactional lifecycle hooks.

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
workspace controller/services, role-grant maintenance, audited decorator and
seeder implementations/registrations from ERP once its schema/data mapping has
been reviewed. Import the framework contracts instead of retaining duplicate
interfaces. Remove legacy ERP copies; the framework global and scoped role sources intentionally coexist. Do not run duplicate audited decorators.
Replace references to `ErpPermissionManagementAuthorizer` with the new
`WorkspacePermissionManagementAuthorizer` only where needed; ordinary consumers
should use `IPermissionManagementAuthorizer` / `IScopedRoleAssignmentAuthorizer`.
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
4. User/role lookups use framework `IUserFinder<Guid>` / `IRoleFinder<Guid>`. Supply role-link behavior
   through `IPermissionRoleAssignments`; Organization composition installs its adapter automatically.
   Without an adapter, scoped roles are empty and unknown shared-role membership is treated
   conservatively for self-escalation checks. A custom Identity integration must include global
   role membership in `HasActiveRoleAssignmentAsync` if it uses global UserRole grants.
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
`AddIdentityPermissions()` (no Organization), projection-only adapters and transactional
Organization-owned role-link cleanup. Do not duplicate user/role queries in each application module.
