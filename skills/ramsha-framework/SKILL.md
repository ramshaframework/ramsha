---
name: ramsha-framework
description: Build, extend, configure, and debug .NET 10 applications and modules using the Ramsha Framework (modularity, AddRamsha/UseRamsha, RamshaEFDbContext, HTTP Unit of Work, Specifications, LocalMessaging, Results/Localization, Settings, Security/Dynamic Claims, and built-in Account/Identity/Jwt/Organization/Permissions/SettingsManagement/Translations modules). Use whenever creating or modifying an application built on Ramsha.
---

# Ramsha Framework

Ramsha is a modular **.NET 10** application framework (76 `src/` projects: framework libraries + opt-in business modules) designed for clean, extensible ASP.NET Core APIs and multi-module systems.

## Mental Model

1. **Everything is a `RamshaModule`:** Modules declare dependencies in `Register(RegisterContext)`, pre-configure options in `Prepare(PrepareContext)`, and register DI services in `BuildServices(BuildServicesContext)`.
2. **Two bootstrap styles:**
   - **Standard ASP.NET Core host (most apps, `SimpleAppDemo`, templates):** `builder.Services.AddRamsha(r => ...)` + `app.UseRamsha()` (or `await app.UseRamshaAsync()`).
   - **Startup-module host:** `builder.AddRamshaApp<MyStartupModule>()` + `app.UseRamsha()`.
3. **One solution file:** Prefer `.slnx` (do **not** keep both `.sln` and `.slnx` in the same root directory — causes `MSB1011`).
4. **Opt-in business modules:** `Account`, `Identity`, `Jwt`, `Organization`, `Permissions`, `SettingsManagement`, `Translations` are added explicitly via `RamshaBuilder` extensions (or `context.DependsOn<...>()`).
5. **Explicit interface-based replacement:**
   - Replace module `DbContext`s via `options.ReplaceDbContext<I...DbContext>()` (never inherit from the module's concrete DbContext).
   - Replace entities/services via `PrepareOptions<RamshaTypeReplacementOptions>(...)`.
6. **HTTP Unit of Work owns request transactions:** Non-read HTTP methods (`POST`/`PUT`/`PATCH`/`DELETE`) automatically open a transactional UoW and buffer responses until commit succeeds. Read methods (`GET`/`HEAD`/`OPTIONS`/`TRACE`) do not open a transaction.
7. **Results over exceptions for domain outcomes:** Application/controller layers return `IRamshaResult` / `RamshaResults.*` localized via `RamshaActionResult`.

## Quick Start (Minimal App)

```csharp
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;
using Ramsha.Localization;
using Ramsha.SettingsManagement.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRamsha(ramsha =>
{
    ramsha
        .AddCaching()
        .AddIdentity()
        .AddAccount()
        .AddAccountJwtAuth()        // or .AddAccountApiAuth() / .AddAccountWebAuth()
        .AddSettingsManagement()
        .AddPermissions()
        .AddTranslations()
        .AddEFPostgreSql();         // or .AddEFSqlServer() / .AddEFSqliteModule()

    // Optional: replace Identity entity/key/service types BEFORE BuildServices runs.
    ramsha.PrepareOptions<RamshaTypeReplacementOptions>(options =>
    {
        options.ReplaceIdentityEntities<AppUser, RamshaIdentityRole<int>, int>();
        options.ReplaceIdentityUserService<AppUserService>();
    });
});

// Register your DbContext (optionally replacing module DbContext contracts).
builder.Services.AddRamshaDbContext<AppDbContext>(options =>
{
    options.AddDefaultRepositories(includeAllEntities: true);
    options.ReplaceDbContext<ISettingsManagementDbContext>();
});

var app = builder.Build();
app.UseRamsha();
app.Run();
```

### Scaffolding Templates

The repository includes two templates under `dotnet-templates/`:
- `SimpleWebApiTemplate` — single-project API (`Program.cs`, `SimpleWebApiTemplateModule`, `Data/SimpleWebApiTemplateDbContext`).
- `CleanWebApiTemplate` — layered modular solution (`Shared`, `Contracts`, `Domain`, `Application`, `Persistence`, `Api`, `Startup`).

CLI quick start (from README):
```bash
ramsha new api MyApp -d
```

## Module Lifecycle

Every module subclasses `RamshaModule` (`src/framework/Ramsha.Core/Modularity/IRamshaModule.cs`):

```csharp
public class OrdersModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<CommonDomainModule>()
               .DependsOn<EntityFrameworkCoreModule>();
    }

    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        // Runs BEFORE BuildServices. Use PrepareOptions<T> so dependent modules see changes.
        context.PrepareOptions<LocalMessagingOptions>(o =>
            o.AddMessagesFromAssembly<OrdersModule>());
    }

    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddRamshaDbContext<OrdersDbContext>();
    }
}
```

Async variants `PrepareAsync` and `BuildServicesAsync` are supported. Modules are deduplicated automatically and topologically sorted so dependencies always execute before dependents. Calling `ConfigureAsync()` twice on the same engine throws `RamshaException`.

## Key Architectural Rules

- **Do not** call `Current.CompleteAsync()` inside HTTP controllers/services — Request Unit of Work middleware owns completion, save, local events, commit, and callbacks.
- **Do not** perform business writes inside `GET` endpoints (they are non-transactional and unbuffered).
- **Do not** trust `OldAccessToken` during JWT refresh — `Account.Auth.JwtAuth` loads fresh claims from the refresh token owner.
- **Do not** treat `Organization` RC/RCB memberships as global Identity roles — dynamic claims refresh only global Identity roles.
- **Always** call `modelBuilder.Configure*()` for every built-in module whose entities you map in a custom DbContext, and keep it **before** `base.OnModelCreating(modelBuilder)` when adding new model types so global filters apply consistently.
- **Always** use `options.ReplaceDbContext<I...DbContext>()` when consolidating or overriding a module DbContext.
- **Always** use `PrepareOptions<T>(...)` (not `services.Configure<T>(...)`) for options consumed during `BuildServices` (such as `RamshaTypeReplacementOptions`, `RamshaCachingOptions`, `LocalMessagingOptions`, `IMvcBuilder`).
- **Always** register `IConfiguration` before calling `services.AddRamsha(...)` when using a standalone `ServiceCollection` outside `WebApplication.CreateBuilder()`.

## Reference Map

Read the relevant reference file before implementing or modifying code in that area:

- **Framework APIs** (Core, DI/`[Injectable]`, Type Replacement, Hooks, Common.Domain/Application/Contracts, EF Core + Interceptors + Providers, Specifications, UnitOfWork & HTTP UoW Pipeline, LocalMessaging, Caching, Files, Localization, Results, Settings, Security & Dynamic Claims, AspNetCore/MVC/JWT):
  -> [`references/framework-apis.md`](references/framework-apis.md)
- **Built-in Business Modules** (Account + ApiAuth/JwtAuth/WebAuth, Identity, Jwt, Organization + Identity/Permissions/Settings, Permissions, SettingsManagement, Translations — builder methods, DbContext configuration, generic controllers, type replacements, routes & policies):
  -> [`references/business-modules.md`](references/business-modules.md)
- **Common Pitfalls & Gotchas** (`PrepareOptions` vs `Configure`, DbContext replacement, HTTP UoW buffering, dynamic claims ordering, `RamshaRefreshToken`, `IConfiguration`, LiteBus static registry, `AsyncLocal` scoping):
  -> [`references/gotchas.md`](references/gotchas.md)

For deep design notes on specific features, also check the Ramsha docs (`docs/http-unit-of-work.md`, `docs/results.md`, `docs/specifications.md`, `docs/organization.md`, `docs/settings.md`, `docs/translations.md`, `docs/identity-dynamic-claims.md`, `docs/permissions-api.md`).
