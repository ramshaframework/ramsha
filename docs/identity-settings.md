# Dynamic Identity security policies

Identity now owns 14 typed setting definitions, automatically registered by
`IdentityContractsModule` and consumed by `IdentityDomainModule`. They appear under
**Identity → Password / Account lockout / Sign-in / Users** in the existing settings
editor, with English/Arabic labels. No new storage tables or migrations are needed.

## Policy names

Use the constants in `Ramsha.Identity.Contracts.IdentitySettingNames`:

| Group | Suffixes | Value type |
|---|---|---|
| `Identity:Password` | `RequiredLength`, `RequiredUniqueChars` | integer |
| `Identity:Password` | `RequireDigit`, `RequireLowercase`, `RequireUppercase`, `RequireNonAlphanumeric` | boolean |
| `Identity:Lockout` | `AllowedForNewUsers` | boolean |
| `Identity:Lockout` | `MaxFailedAccessAttempts` | integer |
| `Identity:Lockout` | `DefaultLockoutMinutes` | number (fractional minutes allowed) |
| `Identity:SignIn` | `RequireConfirmedEmail`, `RequireConfirmedPhoneNumber`, `RequireConfirmedAccount` | boolean |
| `Identity:User` | `RequireUniqueEmail` | boolean |
| `Identity:User` | `AllowedUserNameCharacters` | string |

Join group and suffix with `:`. For example:
`Identity:Password:RequiredLength`. Lockout duration is deliberately stored in
minutes, not a serialized `TimeSpan` string.

## Runtime behavior

The effective policy is resolved asynchronously at the start of each policy-sensitive
operation: **global persisted value (`G`) → configuration (`C`) → declaration default
(`M`)**. Company, branch, role and user overrides are not eligible. Policies are not
self-editable and are not exposed in public client configuration.

Existing `RamshaIdentityOptions.IdentityOptionsAction`, `Configure<IdentityOptions>`
and `ConfigureIdentity(...)` configuration continues to supply declaration defaults.
Saved global values take precedence, and resetting an override returns to configuration
or those defaults. When no `IdentityOptionsAction` is supplied, Ramsha defaults to
an eight-character minimum password length; applications can override it through
Identity options, configuration, or global settings.

Fully qualified names work as configuration keys too, for example:

```json
{
  "Identity": {
    "Password": { "RequiredLength": 10 }
  }
}
```

The settings configuration resolver also keeps the previous group-prefixed key
format with its existing priority, for compatibility.

The registered `UserManager<TUser>` is now the framework's policy-aware manager, not
the plain ASP.NET Identity default. `IdentityAspNetCoreModule` registers
`RamshaSignInManager<TUser>`. Entity/key replacements continue to select the matching
closed manager types. Direct framework manager calls and background jobs work without
HTTP middleware. There is no synchronous wait or global options mutation.

Create (with/without password), add/change/reset password, user validation during
updates, failed-access lockout, username helpers, and sign-in confirmation checks use
current settings. A sign-in attempt shares one snapshot with nested password/lockout
operations. The next operation, even on the same scoped manager, reads settings again.
An already-running operation retains its snapshot. Independent operations/scopes get
independent policy objects. Managers remain scoped and are not safe for concurrent use,
just like EF-backed Identity managers generally.

`IIdentityPolicyProvider.GetAsync()` returns a fresh effective policy when application
code needs to inspect it. Do not use the startup `IOptions<IdentityOptions>.Value` or
an idle manager's `Options` property as a live policy API. Infrastructure sections
(claim types, token providers, stores) retain startup configuration. JWT signing keys,
service/entity/store registration and token lifetimes are not editable policy settings.

Explicit application manager registrations are preserved, not overwritten. Custom user
managers should derive from `RamshaIdentityUserManager<...>` or
`RamshaPolicyUserManager<TUser>`, and custom sign-in managers from
`RamshaSignInManager<TUser>`. Overridden policy operations must call their base method
(or use protected `WithPolicyAsync`). A custom plain ASP.NET manager or a custom validator
which reads a captured startup options object bypasses this behavior and must be updated.

## Save and reset

Use the existing protected Settings management APIs/editor, targeting `G` with an empty
provider key. No new endpoint or permission is introduced. For trusted server code:

```csharp
await settings.SetAsync(IdentitySettingNames.Password.RequiredLength, 12, "G", null);
await settings.SetAsync(IdentitySettingNames.SignIn.RequireConfirmedEmail, true, "G", null);
await settings.SetAsync<string>(IdentitySettingNames.User.AllowedUserNameCharacters,
    "abcdefghijklmnopqrstuvwxyz0123456789", "G", null);
await settings.DeleteAsync(IdentitySettingNames.Password.RequiredLength, "G", null);
```

Here `settings` is `ISettingManager`. Its non-generic string overload accepts **JSON**;
use `SetAsync<string>` for a typed string. JSON `null` resets/inherits. An empty username
character string allows any character; it does not mean reset.

Owning-module typed validation runs before manager/store writes:

- Password length: 1–1024; unique characters: 0–128.
- Failed attempts: 1–1000; lockout duration: greater than zero, at most 43200 minutes.
- Allowed username characters: at most 4096 characters.
- Wrong types and out-of-range values are rejected without changing the stored value.

Runtime reads validate configuration/default values too and fail closed on invalid values
or read errors rather than silently falling back to a stale policy. Code which deliberately
bypasses Settings and writes its tables directly is not a supported management path.

Changes are prospective: existing password hashes are not revalidated, existing username
or email duplicates are not migrated, `AllowedForNewUsers` does not rewrite existing
per-user `LockoutEnabled` flags, and existing lockout end times are not recalculated.
Enabling account confirmation uses the registered `IUserConfirmation<TUser>`. Normal
sign-in checks enforce these policies; explicitly issuing a sign-in cookie through the
low-level `SignInAsync` API still does not perform credential/confirmation validation.
This feature does not revoke existing sessions or JWTs.
