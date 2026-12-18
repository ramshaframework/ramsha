# Permission policy settings

## Scope

`PermissionsSettingDefinitionProvider` declares global, boolean settings in `PermissionsPolicy`.
Definitions live in Contracts, names/options/runtime snapshot contracts in Shared, runtime readers and policy protections in Domain. No dependency on the SettingsManagement module is introduced into Permissions. Without SettingsManagement, declaration defaults are used. With it, existing Settings APIs persist global overrides.

Defaults preserve the preceding branch-override behavior: inheritance and grant management are enabled. There is deliberately **no setting that ignores a provider's existing runtime grants/denials**. Disabling RCB management must not silently resurrect an RC grant hidden by a stored denial.

## Settings

All keys below start with `Permissions:Policy:`:

| Suffix | Meaning |
|---|---|
| `RoleCompanyInheritance` | Consume RC company baselines in branch scope |
| `UserCompanyInheritance` | Consume UC company baselines in branch scope |
| `BranchOverrideManagement` | Permit creating/modifying RCB and UCB states |
| `DirectUserGrantManagement` | Permit creating/modifying U, UC and UCB direct grants |
| `Providers:U:ManagementEnabled` | Permit managing U |
| `Providers:R:ManagementEnabled` | Permit managing R |
| `Providers:RC:ManagementEnabled` | Permit managing RC |
| `Providers:RCB:ManagementEnabled` | Permit managing RCB |
| `Providers:UC:ManagementEnabled` | Permit managing UC |
| `Providers:UCB:ManagementEnabled` | Permit managing UCB |

Definitions allow only G (stored global policy) and M (memory declaration defaults). They are neither public client settings nor user editable. C/U/company overrides are not runtime policy sources. A custom provider explicitly added to host EditableProviders receives a corresponding management setting; registering an arbitrary grant resolver alone does not grant management availability.

Management switches freeze normal application writes, **not evaluation**. Existing local Allow/Deny records are honored even while editing is frozen. Authorized, non-escalating removal is allowed for cleanup. Removing a denial over a positive company baseline remains guarded as a privilege increase and is not a cleanup bypass. Reads remain available according to normal authorization.

Inheritance switches affect evaluation immediately in the next request/scope. Explicit branch allows remain valid with inheritance off; local denies stay stored. Company-only requests do not use branch inheritance. No data or role assignment is deleted or copied.

## Host upper limits

```csharp
services.Configure<PermissionPolicyOptions>(policy =>
{
    policy.EditableProviders.Remove(PermissionProviderNames.RoleCompanyBranch);
    policy.RoleCompanyInheritance = false;
});
```

These are host-owned ceilings, not merely UI defaults. Global settings cannot re-enable a false ceiling or an excluded editable provider. Validation rejects such writes, and the reader intersects persisted data with ceilings defensively. Provider settings never register or activate a resolver/module.

Authentication, organization membership/ownership, self-escalation prevention, delegation ceilings and reserved global administration rules cannot be disabled by policy.

## Management API and authorization

Use the existing Settings APIs (when SettingsManagement is installed):

```http
GET /api/settings/editor?providerName=G&groupName=PermissionsPolicy
POST /api/settings/Permissions%3APolicy%3ARoleCompanyInheritance
Content-Type: application/json

{"providerName":"G","providerKey":null,"settingValue":false}
```

Reset through existing DELETE with `providerName=G`, or POST with a null settingValue. Reset restores the host's declared default; it does not mean false.

Normal settings authorization still applies. In addition, a Permissions-owned `ISettingMutationGuard` requires an authenticated, existing, unlocked actor with a **direct U grant of the configured ManageGlobal permission**, for both writes and resets. General Settings.Update/Reset, a role named Admin or scoped permissions alone are insufficient. The settings editor's CanEdit/CanReset honors the same gate.

Trusted domain managers remain provisioning/server APIs and bypass application authorization, as before. Do not expose them directly to untrusted callers. Hosts replacing SettingsService must preserve owner guards. Value validation and host upper-limit enforcement still apply through normal manager writes.

## Runtime and transport

`IPermissionPolicyAccessor` supplies one immutable, lazy snapshot per DI scope. A read failure/missing/invalid boolean fails closed rather than reverting silently to permissive defaults. A new scope reads settings again; there is no shared positive policy cache. Long-running jobs must create new scopes to refresh policy.

The same reader drives scoped resolvers, role-delegation checks, editor inheritance metadata, provider management capability filtering and resolved target CanUpdate. Changes add (without removing positional constructors):

- Permission provider metadata: `isManagementEnabled`.
- Permissions editor, target options and caller effective snapshot: `policy`.
- Effective `revision`: includes a deterministic effective-policy fingerprint.

`isAllowed` remains provider eligibility, not write authorization. `canUpdate=false` for a frozen target describes normal editing; a separately authorized cleanup operation can still succeed. Resolve/editor outputs remain advisory; the write path always reauthorizes.

## Commit, cache and audit

Generic Settings hooks were added without introducing a Settings → Permissions module dependency:

- `ISettingMutationGuard`: owner checks at the application item boundary, including explicit DELETE and null resets.
- `ISettingChangeObserver`: post-commit notifications from the default settings store. Rolled-back writes do not notify. Secret setting values are redacted.

The Permissions observer clears scoped evaluation/grant caches, requests a global permission-revision bump and records `Permission.Policy.Set` / `Permission.Policy.Reset`. Revision bump and default audit persistence are best effort; this is not a transactional audit outbox. Even if revision invalidation fails, a fresh effective snapshot contains the policy fingerprint.

The current request's policy stays pinned even after a same-scope write; the next request observes the new policy. No migration is required for these settings themselves: they use the existing Settings storage. The prior branch-override change still requires the host-owned `Permission.IsDenied` migration.

## Tests and rollout

Added coverage for definition security, scope pinning, host ceilings, invalid reads, global write/reset authorization, preserved denials under management freeze, inheritance-off behavior, target/editor management metadata, safe cleanup, post-commit/reset/rollback hooks, secret redaction and a real SQLite settings-policy refresh.

The environment has no local .NET SDK. Syntax/JSON/XML checks are not a substitute for compiling and running the regression suite. During verification, the preceding commit's CI exposed convention-discovered callback-only test providers with unresolvable constructors. Their test fixtures now have harmless parameterless constructors; explicitly registered fixture instances retain their callbacks.

Changing inheritance can reduce access and later re-enabling it can expand access for retained assignments. Review the affected scope and warn administrators before changing policy. This implementation does not add an impact-preview endpoint or silently migrate grants.
