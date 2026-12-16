# Dynamic claims and live global Identity roles

## Behavior

Identity refreshes **global role membership** after successful ASP.NET authentication
and before authorization. Reusing a valid JWT or cookie after a committed role
assignment/removal (or role rename) observes the new membership on the next request.
The credential itself is not changed: no JWT reissue, cookie renewal, or role-claim
persistence is performed by this feature.

The refreshed principal feeds `IsInRole`, ASP.NET `RequireRole`/`[Authorize(Roles = ...)]`,
the default `IRolePermissionKeyProvider`, global `R` permission resolution, and
`EffectivePermissionsService`'s `effectiveRoles`. Existing explicit custom permission
key providers still control their own behavior.

**RC/RCB organization memberships are not global Identity roles.** They are neither
queried nor promoted to role claims. Their existing scoped resolvers and overrides
remain independent. User-specific permission assignments are unchanged.

## Layer boundaries

- **Ramsha.Security** owns `IRamshaDynamicClaimsContributor`, its context, and the
  scoped `IRamshaDynamicClaimsTransformer`. It knows neither Identity, EF, nor HTTP.
  Contributors run in ascending `Order`, on a cloned principal. Identity's role
  replacement uses `int.MaxValue` to run after ordinary contributors; reserve that
  order for authoritative replacements. Register contributors as scoped/transient
  implementations of the interface.
- **Ramsha.AspNetCore** adapts the pipeline to `IClaimsTransformation`, the ASP.NET
  authentication extension point shared by cookie/JWT handlers. An existing host
  transformation runs first; live contributors run afterward. Authentication must run
  before authorization, as usual.
- **Identity.Domain** supplies the role contributor and
  `IIdentityRoleMembershipReader<TId>`. The reader uses the actual replacement user
  and key types and has no dependency on HTTP or EF.
- **Identity.Persistence** implements authoritative user liveness + global role names
  in one left-joined query over Identity Users/UserRoles/Roles. It does not query
  Organization or Permissions tables. Soft-deleted users cannot regain roles even
  when ordinary soft-delete filters have been disabled in a trusted scope.

The existing creation-time `IRamshaClaimsPrincipalFactory` /
`IRamshaPrincipalTransformer` pipeline stays separate and unchanged. Use it to build
a login principal; use the dynamic pipeline to refresh a principal already authenticated
by a trusted mechanism.

## Configuration and custom hosts

Enabled by default when Identity is installed:

```csharp
services.Configure<RamshaIdentityDynamicClaimsOptions>(options =>
{
    // Optional: exact ClaimsIdentity.AuthenticationType values, NOT handler scheme names
    // unless the handler actually uses those values. Empty means all authenticated identities.
    options.AuthenticationTypes.Add("Identity.Application");
    options.AdditionalRoleClaimTypes.Add("legacy-role");
});
```

Import `Ramsha.Identity.Shared` for the options. Filtering is useful when external
identities must retain their separate role authority. A principal mixing selected
and unselected authenticated identity types is rejected, not merged. A principal
with no selected identity is intentionally untouched; do not authorize local role
policies against such external identities unintentionally.

The ASP.NET module installs the adapter automatically. If the host registers its own
`IClaimsTransformation` **after** Ramsha's module configuration, call this extension
again **after the host registration and before building the service provider**:

```csharp
services.AddScoped<IClaimsTransformation, MyHostTransformation>();
services.AddRamshaDynamicClaimsAuthentication();
```

Repeated calls without a later replacement are idempotent. Existing transformation
service lifetimes, ownership and effects are retained. As with normal ASP.NET DI,
a later replacement registration without recomposition supersedes the adapter.

## Authoritative replacement and failure handling

- Old roles are removed, not appended. This includes each identity's actual
  `RoleClaimType`, `RamshaClaimsTypes.Role`, `ClaimTypes.Role`, `role`, `roles`, and
  configured aliases. Aliases are removed from auxiliary unauthenticated identities
  too because `ClaimsPrincipal.IsInRole` searches all identities.
- Fresh names are written to each selected identity's `RoleClaimType` and the Ramsha
  role claim type (without duplicate types). Non-role claims are preserved.
- User identifiers (`RamshaClaimsTypes.UserId`, `ClaimTypes.NameIdentifier`, `sub`)
  must agree after conversion to the configured key type. Conflicting valid subjects
  reject the transformation. The scoped contributor also pins the local actor across
  separately authenticated schemes: ASP.NET cannot later merge a cookie for one
  local user with a JWT for another user and combine their authority. A valid and an
  unidentified local principal cannot be combined in the same scope either.
  Missing/malformed identifiers alone receive no local roles; there is no fallback
  to the credential's old roles.
- Missing, soft-deleted or currently locked-out users receive no roles. This is **not
  complete session revocation**: authenticated/user-only policies may still succeed.
  Existing JWT security-stamp and cookie validation are not replaced. Use those
  mechanisms when full session invalidation is required.
- A repository failure propagates; it never authorizes using stale credential roles.
  Error-to-response handling remains the host's responsibility.
- One snapshot (including a failed read) per user is pinned to the current DI scope.
  Repeated/concurrent transformations are memoized by principal object reference,
  not by a claim marker an incoming credential could spoof. Different users' reads
  are serialized to avoid concurrent access to a shared EF context.
- There is no process-wide/distributed membership cache. A fresh scope/request is
  required to observe a mutation committed after the first read in the current scope.

## Custom Identity stores / rollout

Custom `IIdentityUserRepository<TUser,TId>` implementations must implement
`GetRoleMembershipAsync`: return authoritative existence, current lockout state and
**global role names**, honoring cancellation. The default interface implementation
throws `NotSupportedException`; the older optional directory-enrichment
`GetRoleNamesAsync` method is deliberately not used as an authorization fallback.
Alternatively register a trusted scoped `IIdentityRoleMembershipReader<TId>` before
the default registration (or explicitly replace it afterward).

To stage rollout for an unsupported store, explicitly opt out:

```csharp
services.Configure<RamshaIdentityDynamicClaimsOptions>(o => o.Enabled = false);
```

This restores credential-snapshot roles and their normal staleness; it is not a
live-membership mode. No migration/schema change is needed for dynamic claims.

## Trusted non-HTTP work

The reader can be injected directly into jobs/services for the same snapshot:

```csharp
var membership = await reader.ReadAsync(userId, cancellationToken);
```

For claims-based authorization, first refresh the **trusted, authenticated** principal
with `IRamshaDynamicClaimsTransformer.TransformAsync`, then explicitly pass/use the
returned principal for authorization. Merely reading membership does not replace an
ambient principal. Neither API authenticates arbitrary user input or creates a login.
Create a fresh DI scope for each job/unit needing a fresh membership view. The
claims contributor permits one local actor per scope; use separate scopes when
refreshing principals for different users. The membership reader alone can still
read several users in one scope.

## Tests

`DynamicClaimsTests` covers replacement, custom claim types, auxiliary identities,
conflicting/missing subjects, string keys, host composition, idempotence and failure
pinning. `IdentityDynamicClaimsHttpTests` uses signed JWTs, real cookies, SQLite and
TestServer for add/revoke/rename with the same credential, role authorization/global
`R`, query counts, lockout/deletion and trusted non-HTTP scope boundaries.

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --filter 'FullyQualifiedName~DynamicClaims'
```

These tests require the repository's .NET 10 SDK and restored dependencies.
