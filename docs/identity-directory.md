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
  organization-scoped links. Scoped reads use `IScopedRoleAssignmentReader` from the
  `Ramsha.Common.Domain` project and namespace, implemented directly by Organization.
  Common.Domain supplies empty reads when no scoped provider is enabled.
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
role access management and scoped permission evaluation.

## Direct Identity + Permissions composition

There is no separate Permissions/Identity bridge project or builder method. Enable the
existing modules directly:

```csharp
using Ramsha.Permissions;

builder.Services.AddRamsha(r => r.AddIdentity().AddPermissions());
// Reversing the two builder calls is supported as well.
```

Identity supplies the neutral framework finders. Permissions queries
`IUserFinder<Guid>.HasRoleAsync` directly for global shared-role self-escalation checks;
no adapter or scoped-role service supplies global membership. Live database membership
protects writes even when role claims are missing from the token. Ordinary runtime R
keys continue using the existing authenticated claims role-key provider.

Neither base module acquires a dependency on the other or on Organization. Without
Organization, scoped role access reads default to empty. Non-Identity applications can
provide the same framework finder contracts, including accurate `HasRoleAsync` behavior.
The default finder returns no active user, so management fails closed when no provider
exists. Management targets still use Guid; general framework finders retain their
configured key types without silently converting int/string identities to Guid.

## Optional Organization layer

```csharp
using Ramsha.Permissions.Organization;

// Built-in Identity: explicitly enable Identity and its role-deletion hook.
builder.Services.AddRamsha(r => r.AddIdentity().AddOrganizationIdentity().AddPermissions().AddOrganizationPermissions());
```

`AddOrganizationPermissions()` depends only on Permissions/Organization Contracts and
neutral framework services. It does not enable either Application module, built-in APIs,
persistence, Organization middleware, Identity or its cleanup hook. The host explicitly
enables the full roots or the single PermissionsApplicationModule and
OrganizationApplicationModule with its own infrastructure (or supplies contract implementations). The explicit calls above select built-in Identity; custom user systems
can register framework finders and omit both Identity calls. The integration adds UC/UCB,
scoped assignment reads, organization-target management and delegated role-assignment policy.
It adds independent RC/RCB resolvers and separate RoleCompanyAssignment / RoleBranchAssignment
user-role membership sources, without replacing global R. Scoped sources read only
RC/RCB grants, never R grants. Global permission grants never create organization
membership. See [Scoped role access](scoped-role-access.md) for keys, management,
security and the breaking application-owned storage upgrade.

## Role deletion ownership and rollback

`IIdentityRoleDeletionHandler<TId>` is an optional Identity-owned dependent-cleanup hook.
The default Ramsha RoleManager opens/joins the owning transaction when handlers are present,
executes dependent cleanup before completing, and rolls back the whole deletion on failure.
Explicit application RoleManager registrations remain authoritative; custom overrides must
retain the base implementation or preserve this transactional hook contract themselves.

Organization.Identity owns only the Identity-specific `OrganizationRoleDeletionHandler`,
which removes its scoped links. The assignment service and controller are registered with
Organization itself, owned by Organization.Application and Organization.Api, respectively.
It works **without Permissions workspace**. Identity's ordinary manager and the optional
Organization cleanup hook remain in use. Permissions does not replace the RoleManager
and does not rename/delete R/RC/RCB grants or guard orphan-name reuse.
Those exact-name grants remain unchanged; review them explicitly before renaming,
deleting or reusing a role name. Reuse can make surviving grants applicable again.

## ERP upgrade

- Replace `IIdentityDirectory<TId>` and `IUserExistenceChecker` with the framework
  finders above; the old contracts are removed, not aliased.
- `IPermissionIdentityDirectory`, `PermissionIdentityUser` / `PermissionIdentityRole`,
  `IOrganizationRoleDirectory` and their projection adapters/default are removed.
  Custom user systems register framework finders instead.
- The former permission grant-maintenance service/contract and Permissions RoleManager decorator are removed. Remove any application registrations or calls to those deleted APIs.
- Keep separate AppIdentityDbContext, AppPermissionsDbContext and AppOrganizationDbContext.
  Ordinary UserRole and R keys remain unchanged. Scoped role storage now requires
  an explicit application-owned migration; no migration, seeding or key conversion
  is generated/applied automatically. See the scoped role access upgrade guide.

## Role flags and management API upgrade

See [Identity role management](identity-role-management.md) for `IsDefault`/`IsSystem`,
parameterless role listing, explicit management authorization and JSON mutation bodies.
The neutral role finder exposes both flags without changing role-name permission keys.
