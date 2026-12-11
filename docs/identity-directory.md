# Shared Identity directory and optional Permissions integration

## One user/role reader, not one database query service per module

`Ramsha.Identity.Contracts.IIdentityDirectory<TId>` is the reusable **trusted in-process**
reader for Identity user/role data. Identity owns its implementation and queries. A module
that only needs a user's name or a role's label should inject this contract rather than
introducing its own user/role repository or copying directory queries.

```csharp
using Ramsha.Identity.Contracts;

public sealed class DocumentOwnerReader(IIdentityDirectory<Guid> identities)
{
    // The owning application service must authorize document access before calling this.
    public async Task<string?> GetOwnerNameAsync(Guid userId, CancellationToken ct)
        => (await identities.FindUserAsync(userId, ct))?.UserName;
}
```

- Contracts expose only IDs, names, email, current lockout state, and base-role metadata.
  Password hashes, tokens, claims and security stamps never leave Identity entities.
- Lookup by ID, stable ordered bounded search (1..200), deduplicated batched ID reads
  (sequential chunks of 200), exact ordinal role-name lookup and live global UserRole membership.
- Uses the configured Identity repositories/entities and existing context replacement system.
  The shared contract supports Guid, int and string key configurations. Consumers use their
  application's actual key type. It is not tied to Permissions or Organization.
- Repository specifications apply filtering/ordering/limit before materialization and project
  minimal records. Reads are not a cross-request cache; lockout, names and memberships stay live.
- No public API route or automatic client exposure is added. This directory is **not** an
  authorization service. A business module authorizes its own resource and permitted visibility
  before exposing lookup/search results. Do not make it an anonymous user/email enumeration API.

## Why there are still small adapters

A module can reference Identity.Contracts directly when Identity is an explicit dependency.
A module intended to work with custom/non-Identity user systems may keep a narrow consumer-owned
port. That adapter maps the shared reader's result to the module's vocabulary; it must not
reimplement search, lockout queries or batch/paging logic.

- `Permissions.Identity.IdentityPermissionDirectory` projects the shared reader to Permissions'
  optional identity port. Base Permissions therefore has **no Identity dependency**.
- `Organization.Identity.IdentityOrganizationDirectory` projects to Organization's user-existence/
  active-user/role-info ports. Standalone Organization still works with a different user system.

Neither adapter reads EF tables or implements a second user/role query engine. Other modules
are not required to create one just to display users or roles.

## Identity-only Permissions integration

Reference `Ramsha.Permissions.Identity` and enable:

```csharp
using Ramsha.Permissions.Identity;

builder.Services.AddRamsha(r => r.AddIdentityPermissions());
```

This composes the existing Identity module and Permissions workspace. It installs the shared
reader projection, global UserRole membership guard and role-name grant maintenance. It does
not reference, enable or require Organization, its tables, middleware, memberships or scopes.
Ordinary runtime R keys continue using the existing claims role-key provider. Live database
UserRole membership also protects shared-role writes against indirect self-escalation, even
when a stale token omits role claims.

This bridge currently requires **Guid** keys because Permissions management target contracts
use Guid. That restriction does not apply to the general Identity directory.

## Optional Organization layer

```csharp
using Ramsha.Permissions.Organization;

builder.Services.AddRamsha(r => r.AddOrganizationPermissions());
```

This composes IdentityPermissionsModule and OrganizationIdentityModule, then adds only UC/UCB,
scoped assignment reads, organization-target management and delegated role-assignment policy.
Its scoped role-link adapter replaces the unscoped adapter; it does not fall back to global
UserRole/JWT roles when a company/branch scope is absent. Base module families have no reverse
references to either integration project.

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

- General cross-module user/role reads should use `IIdentityDirectory<TId>` from Identity.Contracts.
- `IdentityPermissionDirectory` and `PermissionAwareRoleManager` moved from Permissions.Organization
  to Permissions.Identity; the directory adapter is non-generic because the shared Identity reader
  already resolves replacement entity types. Update imports and custom registrations.
- Organization's projection adapter is also non-generic and consumes the shared directory.
- Keep separate AppIdentityDbContext, AppPermissionsDbContext and AppOrganizationDbContext.
  No tables, schema, grant key formats, ordinary UserRole rows or routes changed in this work.
  No migration, automatic seeding or key conversion is generated/applied.
