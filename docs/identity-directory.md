# Framework user/role finders and optional Identity integrations

## Neutral contracts, provider-owned queries

`Ramsha.Common.Domain` owns **`IUserFinder<TId>`** and **`IRoleFinder<TId>`**,
with the minimal `UserInfo<TId>` and `RoleInfo<TId>` read models. Consumers need
neither Identity.Contracts nor a module-specific user/role directory port.
Identity implements each finder independently through its configured repositories.
Applications with a different user system implement these same framework contracts.

```csharp
using Ramsha.Common.Domain;

public sealed class DocumentOwnerReader(IUserFinder<Guid> users)
{
    // Authorize access to the document before reading/exposing its owner metadata.
    public async Task<string?> GetOwnerNameAsync(Guid userId, CancellationToken ct)
        => (await users.FindAsync(userId, ct))?.UserName;
}
```

| Contract | Operations |
| --- | --- |
| `IUserFinder<TId>` | `FindAsync`, `ExistsAsync`, `SearchAsync`, `FindByIdsAsync`, `HasRoleAsync` |
| `IRoleFinder<TId>` | `FindAsync`, `FindByNameAsync`, `SearchAsync`, `FindByIdsAsync` |

- Minimal projections expose IDs, names, email, live lockout and base-role metadata;
  never password hashes, tokens, claims or security stamps.
- Identity searches are stably ordered and bounded to 1..200; batch reads deduplicate
  IDs and query sequential chunks of 200. Filtering/projection happens in the repository.
  Null/whitespace search means no search filter. Exact role-name lookup uses ordinal comparison.
- `ExistsAsync` means the user exists, **not** that it is active. Consumers requiring
  an active user check `FindAsync(...) is { IsLockedOut: false }` separately.
- `HasRoleAsync` checks live **global UserRole membership**, not JWT claims or
  organization-scoped links. Scoped reads remain with `IOrganizationRoleAssignmentReader`.
- General finders support the configured Guid, int or string key/entity replacements.
  Each Identity finder depends only on its own repository and the UoW manager.
- Framework defaults return null/false/empty and honor cancellation without Identity.
  Identity registers configured providers over framework fallbacks; explicitly registered
  application finders are preserved. Use closed `IUserFinder<YourKey>` / `IRoleFinder<YourKey>`
  registrations when overriding an installed Identity provider.
- This is a **trusted in-process read API**, not an authorization boundary or public
  enumeration endpoint. The caller authorizes resource access and metadata visibility.
  No public routes, cross-request caches or automatic client exposure are introduced.

## Direct consumers, no duplicate directory adapters

Permissions and Organization consume the framework finders directly. They do not
copy user/role queries or maintain alternate lookup DTOs/defaults. Base modules remain
independent of Identity; only optional integration projects enable Identity-specific
role lifecycle behavior and scoped runtime role keys.

## Identity-only Permissions integration

Reference `Ramsha.Permissions.Identity` and enable:

```csharp
using Ramsha.Permissions.Identity;

builder.Services.AddRamsha(r => r.AddIdentityPermissions());
```

This composes the existing Identity module and Permissions workspace. It enables Identity-backed framework
finders, the global UserRole membership guard and role-name grant maintenance. It does
not reference, enable or require Organization, its tables, middleware, memberships or scopes.
Ordinary runtime R keys continue using the existing claims role-key provider. Live database
UserRole membership also protects shared-role writes against indirect self-escalation, even
when a stale token omits role claims.

This bridge currently requires **Guid** keys because Permissions management target contracts
use Guid. That restriction does not apply to the general framework finders.

## Optional Organization layer

```csharp
using Ramsha.Permissions.Organization;

builder.Services.AddRamsha(r => r.AddOrganizationPermissions());
```

This composes IdentityPermissionsModule and OrganizationIdentityModule, then adds only UC/UCB,
scoped assignment reads, organization-target management and delegated role-assignment policy.
It adds `ScopedRolePermissionValueResolver` without replacing global role resolution.
Global roles apply across all companies/branches, while scoped roles add permissions only
within their valid assignment scope. Both read the same R + exact RoleName grants.
The role-link adapter checks both global UserRole and scoped membership for shared-role
self-escalation protection. Global permission grants never create organization membership.
Base module families have no reverse references to either integration project.

## Role deletion ownership and rollback

`IIdentityRoleDeletionHandler<TId>` is an optional Identity-owned dependent-cleanup hook.
The default Ramsha RoleManager opens/joins the owning transaction when handlers are present,
executes dependent cleanup before completing, and rolls back the whole deletion on failure.
Explicit application RoleManager registrations remain authoritative; custom overrides must
retain the base implementation or preserve this transactional hook contract themselves.

Organization.Identity owns `OrganizationRoleDeletionHandler`, which removes its scoped links.
It works **without Permissions.Identity**. Permissions.Identity's manager maintains permission
R grants and never references an Organization entity/repository. The two operations join the
owning transaction; rollback publishes no success audit/revision. Existing post-commit audit
writes deliberately retain their separate UoW and do not change this primary-write atomicity.

## ERP upgrade

- Replace `IIdentityDirectory<TId>` and `IUserExistenceChecker` with the framework
  finders above; the old contracts are removed, not aliased.
- `IPermissionIdentityDirectory`, `PermissionIdentityUser` / `PermissionIdentityRole`,
  `IOrganizationRoleDirectory` and their projection adapters/default are removed.
  Custom user systems register framework finders instead.
- `PermissionAwareRoleManager` lives in Permissions.Identity, not Permissions.Organization.
- Keep separate AppIdentityDbContext, AppPermissionsDbContext and AppOrganizationDbContext.
  No schema, grant keys, ordinary UserRole rows or routes changed. No migration,
  automatic seeding or key conversion is generated/applied.
