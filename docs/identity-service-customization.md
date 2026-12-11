# Identity service customization

Identity now has a small application-facing facade over the existing generic
infrastructure. No user/role tables, routes, DTO shapes, authorization policies,
password rules or token behavior are changed by this feature. It is not the
separate production-security hardening discussed for Identity/Account.

## Default DTOs and Guid keys: no generics

```csharp
using Microsoft.Extensions.Logging;
using Ramsha;
using Ramsha.Identity.Application;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;

public sealed class AppUserService(ILogger<AppUserService> logger)
    : RamshaIdentityUserService
{
    public override Task<RamshaResult<string>> Create(
        CreateRamshaIdentityUserDto dto)
    {
        // Perform the application's validation/policy here as appropriate.
        // Never log passwords or tokens.
        logger.LogInformation("Creating an Identity user");
        return base.Create(dto);
    }
}

public sealed class AppRoleService : RamshaIdentityRoleService
{
    public override Task<RamshaResult<string>> Create(
        CreateRamshaIdentityRoleDto dto)
        => base.Create(dto);
}
```

Register in the existing AddRamsha configuration:

```csharp
services.AddRamsha(ramsha => ramsha.AddIdentity(identity => identity
    .ReplaceUserService<AppUserService>()
    .ReplaceRoleService<AppRoleService>()));
```

These replacements bind to the exact closed interfaces used by the existing
generic controllers. Do not separately register an unrelated closed generic
service or manually replace the controllers.

For module-based composition, depend on `IdentityModule` as usual, and configure
replacements in **Prepare**, not BuildServices:

```csharp
public override void Prepare(PrepareContext context)
{
    context.PrepareOptions<RamshaIdentityServiceOptions>(identity => identity
        .ReplaceUserService<AppUserService>()
        .ReplaceRoleService<AppRoleService>());
}
```

The existing `RamshaIdentityBuilder(IServiceCollection)` also exposes
`ReplaceUserService<T>()` / `ReplaceRoleService<T>()`; invoke those during Prepare
before application-service registration. The AddIdentity overload is the usual
host entry point.

With default DTOs/Guid, consumers can inject the new non-generic convenience
contracts:

```csharp
IRamshaIdentityUserService users;
IRamshaIdentityRoleService roles;
```

They dispatch to the selected public services, including legacy replacements.
They do not bypass application overrides. Registrations retain transient lifetime;
resolve services in the appropriate request/job scope, not as singleton captures.

## Custom DTOs or identity key: four public types, no relationship types

For customized contracts, inherit the matching facade base:

```csharp
public sealed class AppUserService
    : RamshaIdentityUserServiceBase<
        AppUserDto, CreateAppUserDto, UpdateAppUserDto, string>
{
    public override Task<RamshaResult<string>> Create(CreateAppUserDto dto)
        => base.Create(dto);
}

public sealed class AppRoleService
    : RamshaIdentityRoleServiceBase<
        AppRoleDto, CreateAppRoleDto, UpdateAppRoleDto, string>
{
}
```

Replace `string` with the actual configured key type, including `Guid` or `int`.
Continue selecting the entity/key/DTO types with the existing type-replacement
configuration. For example:

```csharp
services.AddRamsha(ramsha => ramsha
    .AddIdentity(identity => identity.ReplaceUserService<AppUserService>())
    .PrepareOptions<RamshaTypeReplacementOptions>(types =>
    {
        types.ReplaceIdentityEntities<AppUser, AppRole, string>();
        types.ReplaceBase<RamshaIdentityUserDto, AppUserDto>();
        types.ReplaceBase<CreateRamshaIdentityUserDto, CreateAppUserDto>();
        types.ReplaceBase<UpdateRamshaIdentityUserDto, UpdateAppUserDto>();
    }));
```

Here `AppUser` / `AppRole` derive from the existing string-key identity entity
bases. The service base does **not** require their types or any user-role,
role-claim, user-login or user-token types; those come from the configured generic
backend. Replacement selection is deferred until all Prepare actions have run, so
putting AddIdentity before the entity/DTO configuration is supported.

Consume the existing typed contract for customized DTO/key configurations:

```csharp
IRamshaIdentityUserService<
    AppUserDto, CreateAppUserDto, UpdateAppUserDto, string> users;
```

The non-generic convenience aliases are registered only when the DTO/key contract
is exactly the default. Custom **entity** types alone do not disable the aliases
if DTOs and key remain the defaults.

## What base calls do

All facade operations are virtual. `base.Create`, `base.Get`, role operations,
password operations, etc. delegate to the original configured generic service
through a separate internal DI binding. They never resolve the replacement's own
public interface recursively. There is no `dynamic`, second container, manual
manager construction or duplicated CRUD logic in the facade.

`RamshaService.ServiceProvider` is injected by the existing Ramsha service factory.
Use the supplied registration API. For a manually constructed unit-test instance,
set that property to the test scope's provider, or override the protected typed
`Implementation` property with a test double.

The facade is intended for operation-level customization. The advanced generic
services remain available when overriding entity-level mapping hooks such as
`MapCreate`, `MapUpdate`, `ToDto`, or key generation is necessary. This feature
does not change existing key-generation behavior.

## Compatibility and diagnostics

- All existing generic class/interface signatures and old replacement APIs remain.
- Existing routes and the generic controllers remain unchanged.
- The legacy role replacement helper can now also be called as an extension method.
- Do not configure both the old service-type replacement and the new service
  replacement for the **same** service. This reports a clear configuration error.
  Different services can use different mechanisms during gradual migration.
- A non-concrete service or DTO/key contract mismatch fails while application
  services are registered, with the selected type and expected contract in the
  diagnostic.
- An Identity init contributor checks service construction in the real startup
  scope, including the backend used by facades. Missing constructor/manager/store
  dependencies therefore fail during normal Ramsha initialization, before requests.
  It invokes no CRUD methods or SQL itself (constructors remain application-owned).
- Initialize Ramsha with the normal `UseRamsha`/engine initialization path. Building
  a plain ServiceProvider without initializing Ramsha does not run init contributors.
- Low-level manual DI changes performed after module registration are still the
  host's responsibility; the supported replacement helper supplies type checks and
  consistent controller bindings.

Tests exercise default/custom DTO/key controllers over HTTP, entity-only
customization, non-generic aliases, delegation, legacy compatibility, all user
operations and early configuration/dependency errors.
